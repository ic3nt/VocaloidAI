using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;

[RequireComponent(typeof(TMP_InputField))]
public class InputFieldManager : MonoBehaviour
{
    [Header("Slide Animation")]
    [SerializeField] private float slideDuration = 0.5f;
    [SerializeField] private float slideDistance = 100f;
    [SerializeField] private Ease slideEase = Ease.OutBack;

    [Header("Tilt Animation")]
    [SerializeField] private float tiltAngle = 5f;
    [SerializeField] private float tiltDuration = 0.3f;

    [Header("Shake Animation")]
    [SerializeField] private float shakeStrength = 5f;
    [SerializeField] private float shakeDuration = 0.1f;
    [SerializeField] private float maxShakeImpact = 10f;
    [SerializeField] private float cooldownRate = 1f;
    [SerializeField] private float returnToPositionDuration = 0.5f;

    private Camera camera;
    private TMP_InputField inputField;
    private RectTransform rectTransform;
    private Vector2 originalPosition;
    private Vector3 originalRotation;
    private bool isOpen = false;
    private float lastInputTime;
    private float shakeImpact = 0f;
    private Sequence returnSequence;
    private Sequence openCloseSequence;

    public event System.Action<string> OnSubmitPressed;

    private void Awake()
    {
        camera = Camera.main;
        inputField = GetComponent<TMP_InputField>();
        rectTransform = GetComponent<RectTransform>();
        originalPosition = rectTransform.anchoredPosition;
        originalRotation = rectTransform.localEulerAngles;

        rectTransform.anchoredPosition = new Vector2(originalPosition.x, originalPosition.y - slideDistance);
        rectTransform.localEulerAngles = new Vector3(tiltAngle, 0, 0);
        isOpen = false;

        inputField.onValueChanged.AddListener(OnTextInput);
        inputField.onEndEdit.AddListener(OnEndEdit);
        inputField.onSubmit.AddListener(OnSubmit);
    }

    private void OnDestroy()
    {
        if (returnSequence != null && returnSequence.IsActive()) returnSequence.Kill();
        if (openCloseSequence != null && openCloseSequence.IsActive()) openCloseSequence.Kill();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleInputField();
        }

        if (Time.time - lastInputTime > 0.2f && shakeImpact > 0)
        {
            shakeImpact = Mathf.Max(0, shakeImpact - cooldownRate * Time.deltaTime * maxShakeImpact);

            if (shakeImpact < 0.1f && isOpen)
            {
                ReturnToOriginalPosition();
            }
        }
    }

    private void ToggleInputField()
    {
        isOpen = !isOpen;

        if (openCloseSequence != null && openCloseSequence.IsActive())
            openCloseSequence.Kill();

        openCloseSequence = DOTween.Sequence();

        if (isOpen)
        {
            // Анимация открытия с наклоном
            openCloseSequence
                .Append(rectTransform.DOAnchorPosY(originalPosition.y, slideDuration).SetEase(slideEase))
                .Join(rectTransform.DOLocalRotate(originalRotation, tiltDuration).SetEase(Ease.OutBack));
            inputField.interactable = true;
            camera.GetComponent<FreeCamera>().SwitchToLockedMode();
            camera.GetComponent<FreeCamera>().ToggleCursorLock();
        }
        else
        {
            openCloseSequence
                .Append(rectTransform.DOAnchorPosY(originalPosition.y - slideDistance, slideDuration).SetEase(slideEase))
                .Join(rectTransform.DOLocalRotate(new Vector3(tiltAngle, 0, 0), tiltDuration).SetEase(Ease.InBack));
            inputField.interactable = false;
            camera.GetComponent<FreeCamera>().SwitchToFreeMode();
            camera.GetComponent<FreeCamera>().ToggleCursorLock();

            shakeImpact = 0f;
        }
    }

    private void OnTextInput(string text)
    {
        float timeSinceLastInput = Time.time - lastInputTime;
        lastInputTime = Time.time;

        if (timeSinceLastInput < 0.2f)
        {
            shakeImpact = Mathf.Min(maxShakeImpact, shakeImpact + (0.2f - timeSinceLastInput) * 50f);
        }

        if (returnSequence != null && returnSequence.IsActive())
            returnSequence.Kill();

        rectTransform.DOComplete();
        rectTransform.DOShakePosition(shakeDuration, shakeStrength * (shakeImpact / maxShakeImpact), 20, 90, false, true)
            .OnComplete(() => {
                if (shakeImpact < 0.1f && isOpen)
                {
                    ReturnToOriginalPosition();
                }
            });
    }

    private void OnEndEdit(string text)
    {
        ReturnToOriginalPosition();
    }
    private void OnSubmit(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            ToggleInputField();
            OnSubmitPressed?.Invoke(text);
        }
    }

    private void ReturnToOriginalPosition()
    {
        if (!isOpen) return;

        if (returnSequence != null && returnSequence.IsActive())
            returnSequence.Kill();

        returnSequence = DOTween.Sequence();
        returnSequence
            .Append(rectTransform.DOAnchorPos(originalPosition, returnToPositionDuration).SetEase(Ease.OutQuad))
            .Join(rectTransform.DOLocalRotate(originalRotation, returnToPositionDuration).SetEase(Ease.OutQuad));
    }
}