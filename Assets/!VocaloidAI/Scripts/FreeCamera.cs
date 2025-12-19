using UnityEngine;

public class FreeCamera : MonoBehaviour
{
    public enum CameraMode
    {
        Free,
        Locked,
        FollowTarget
    }

    [Header("Camera Modes")]
    public CameraMode currentMode = CameraMode.Free;
    public Transform target;
    public Vector3 targetOffset = new Vector3(0, 2f, 0);

    [Header("Movement Settings")]
    public float moveSpeed = 10f;
    public float sprintMultiplier = 2f;
    public float rotationSpeed = 5f;
    public float zoomSpeed = 10f;
    public float minZoomDistance = 1f;
    public float maxZoomDistance = 20f;
    public float verticalMoveSpeed = 5f;

    [Header("Rotation Settings")]
    public float minVerticalAngle = -90f;
    public float maxVerticalAngle = 90f;
    public bool invertYAxis = false;
    public bool invertXAxis = false;
    public float rotationSmoothing = 5f;

    [Header("Input Settings")]
    public string horizontalAxis = "Horizontal";
    public string verticalAxis = "Vertical";
    public string mouseXAxis = "Mouse X";
    public string mouseYAxis = "Mouse Y";
    public string scrollAxis = "Mouse ScrollWheel";
    public KeyCode lockCursorKey = KeyCode.LeftAlt;
    public KeyCode sprintKey = KeyCode.LeftShift;
    public KeyCode switchModeKey = KeyCode.Space;
    public KeyCode moveUpKey = KeyCode.E;
    public KeyCode moveDownKey = KeyCode.Q;

    [Header("Follow Settings")]
    public float followDistance = 5f;
    public float followHeight = 2f;
    public float followDamping = 5f;
    public float rotationDamping = 3f;
    public float followPositionThreshold = 0.1f;
    public float followRotationThreshold = 0.5f;

    [Header("Collision Settings")]
    public bool avoidClipping = true;
    public LayerMask collisionLayers;
    public float clipOffset = 0.5f;
    public float sphereCastRadius = 0.3f;

    private Vector3 _currentRotation;
    private Vector3 _smoothVelocity;
    private bool _cursorLocked = true;
    private float _currentZoomDistance;
    private Camera _camera;
    private Vector3 _rotationVelocity;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        if (_camera == null)
        {
            _camera = Camera.main;
        }

        _currentRotation = transform.eulerAngles;
        _currentZoomDistance = followDistance;

        UpdateCursorLock();
    }

    private void Update()
    {
        HandleInput();
        UpdateCursorLock();
    }

    private void LateUpdate()
    {
        switch (currentMode)
        {
            case CameraMode.Free:
                FreeMovement();
                break;
            case CameraMode.Locked:
                LockedMovement();
                break;
            case CameraMode.FollowTarget:
                if (target != null)
                {
                    FollowTarget();
                }
                else
                {
                    currentMode = CameraMode.Free;
                }
                break;
        }
    }

    private void HandleInput()
    {
        if (Input.GetKeyDown(lockCursorKey))
        {
            _cursorLocked = !_cursorLocked;
        }

        if (Input.GetKeyDown(switchModeKey))
        {
            SwitchCameraMode();
        }

        float scroll = Input.GetAxis(scrollAxis);
        _currentZoomDistance = Mathf.Clamp(_currentZoomDistance - scroll * zoomSpeed, minZoomDistance, maxZoomDistance);
    }

    private void SwitchCameraMode()
    {
        currentMode = (CameraMode)(((int)currentMode + 1) % System.Enum.GetValues(typeof(CameraMode)).Length);
    }

    private void UpdateCursorLock()
    {
        Cursor.lockState = _cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !_cursorLocked;
    }

    private void FreeMovement()
    {
        if (_cursorLocked)
        {
            float mouseX = Input.GetAxis(mouseXAxis) * rotationSpeed;
            float mouseY = Input.GetAxis(mouseYAxis) * rotationSpeed;

            if (invertXAxis) mouseX *= -1;
            if (invertYAxis) mouseY *= -1;

            _currentRotation.y += mouseX;
            _currentRotation.x -= mouseY;
            _currentRotation.x = Mathf.Clamp(_currentRotation.x, minVerticalAngle, maxVerticalAngle);

            // Apply smoothed rotation
            Quaternion targetRotation = Quaternion.Euler(_currentRotation);
            transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, rotationSmoothing * Time.deltaTime);
        }

        float horizontal = Input.GetAxis(horizontalAxis);
        float vertical = Input.GetAxis(verticalAxis);

        Vector3 direction = new Vector3(horizontal, 0, vertical).normalized;
        float speed = moveSpeed;

        if (Input.GetKey(sprintKey))
        {
            speed *= sprintMultiplier;
        }

        if (direction.magnitude >= 0.1f)
        {
            Vector3 moveDirection = transform.TransformDirection(direction) * speed * Time.deltaTime;
            transform.position += moveDirection;
        }

        if (Input.GetKey(moveDownKey))
        {
            transform.position += Vector3.down * verticalMoveSpeed * Time.deltaTime;
        }
        if (Input.GetKey(moveUpKey))
        {
            transform.position += Vector3.up * verticalMoveSpeed * Time.deltaTime;
        }
    }

    private void LockedMovement()
    {
        float mouseX = Input.GetAxis(mouseXAxis) * rotationSpeed;
        float mouseY = Input.GetAxis(mouseYAxis) * rotationSpeed;

        if (invertXAxis) mouseX *= -1;
        if (invertYAxis) mouseY *= -1;

        _currentRotation.y += mouseX;
        _currentRotation.x -= mouseY;
        _currentRotation.x = Mathf.Clamp(_currentRotation.x, minVerticalAngle, maxVerticalAngle);

        Quaternion targetRotation = Quaternion.Euler(_currentRotation);
        transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, rotationSmoothing * Time.deltaTime);
    }

    private void FollowTarget()
    {
        Vector3 desiredPosition = target.position + targetOffset - transform.forward * _currentZoomDistance;

        if (avoidClipping)
        {
            RaycastHit hit;
            Vector3 direction = (desiredPosition - (target.position + targetOffset)).normalized;
            float distance = Vector3.Distance(target.position + targetOffset, desiredPosition);

            if (Physics.SphereCast(target.position + targetOffset, sphereCastRadius, direction, out hit, distance, collisionLayers))
            {
                desiredPosition = hit.point + hit.normal * clipOffset;
                _currentZoomDistance = Vector3.Distance(target.position + targetOffset, desiredPosition);
            }
        }

        if (Vector3.Distance(transform.position, desiredPosition) > followPositionThreshold)
        {
            transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref _smoothVelocity, followDamping * Time.deltaTime);
        }

        Quaternion targetRotation = Quaternion.LookRotation((target.position + targetOffset) - transform.position);
        if (Quaternion.Angle(transform.rotation, targetRotation) > followRotationThreshold)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationDamping * Time.deltaTime);
        }
    }

    private void OnGUI()
    {
        if (Application.isPlaying)
        {
            GUIStyle rainbowStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };

            rainbowStyle.normal.textColor = GetRainbowColor(0f);
            GUI.Label(new Rect(10, 10, 300, 20), $"Camera Mode: {currentMode}", rainbowStyle);

            if (target != null)
            {
                rainbowStyle.normal.textColor = GetRainbowColor(0.33f);
                GUI.Label(new Rect(10, 30, 300, 20), $"Target: {target.name}", rainbowStyle);
            }

            rainbowStyle.normal.textColor = GetRainbowColor(0.66f);
            GUI.Label(new Rect(10, 50, 300, 20), $"Cursor Locked: {_cursorLocked}", rainbowStyle);
        }
    }

    private Color GetRainbowColor(float phaseOffset)
    {
        float time = Time.time * 0.5f;
        float r = Mathf.Sin(time + phaseOffset) * 0.5f + 0.5f;
        float g = Mathf.Sin(time + 2f * Mathf.PI / 3f + phaseOffset) * 0.5f + 0.5f;
        float b = Mathf.Sin(time + 4f * Mathf.PI / 3f + phaseOffset) * 0.5f + 0.5f;
        return new Color(r, g, b);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (newTarget != null)
        {
            currentMode = CameraMode.FollowTarget;
        }
    }

    public void SwitchToFreeMode()
    {
        currentMode = CameraMode.Free;
    }

    public void SwitchToLockedMode()
    {
        currentMode = CameraMode.Locked;
    }

    public void ToggleCursorLock()
    {
        _cursorLocked = !_cursorLocked;
        UpdateCursorLock();
    }

    public void SetRotation(Vector3 eulerAngles)
    {
        _currentRotation = eulerAngles;
        _currentRotation.x = Mathf.Clamp(_currentRotation.x, minVerticalAngle, maxVerticalAngle);
        transform.rotation = Quaternion.Euler(_currentRotation);
    }
}