using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.Networking;
using System.Text;
using Newtonsoft.Json.Linq;
using DG.Tweening;

public class AIController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private TMP_Text responseText;
    [SerializeField] private RectTransform aiWindow;
    [SerializeField] private GameObject loadingWindow;

    [Header("AI Settings")]
    [SerializeField] private float typingSpeed = 0.05f;

    [Header("TTS Settings")]
    [SerializeField] private bool enableTTS = true;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private int chunkSize = 100;

    [Header("Voicevox Settings")]
    [SerializeField] private string voicevoxUrl = "http://127.0.0.1:50021";
    [SerializeField] private int speakerId = 1;

    private bool isProcessing = false;
    private Queue<AudioClip> ttsQueue = new Queue<AudioClip>();
    private bool isPlaying = false;

    [Header("API Settings")]
    [SerializeField] private string apiKey = "YOUR_API_KEY";
    private string apiUrl = "https://openrouter.ai/api/v1/chat/completions";

    private void Start()
    {
        if (responseText) responseText.text = "";

        InputFieldManager inputManager = FindObjectOfType<InputFieldManager>();
        if (inputManager != null)
            inputManager.OnSubmitPressed += ProcessAIRequest;

        if (aiWindow != null)
            aiWindow.localScale = Vector3.zero;
    }

    public void ProcessAIRequest(string prompt)
    {
        if (isProcessing || string.IsNullOrEmpty(prompt)) return;
        StartCoroutine(OpenWindowRoutine(prompt));
    }

    private IEnumerator OpenWindowRoutine(string prompt)
    {
        if (aiWindow != null)
            aiWindow.DOScale(Vector3.one, 0.3f).SetEase(Ease.OutBack);

        yield return RequestRoutine(prompt);
    }

    private IEnumerator CloseWindowRoutine()
    {
        if (aiWindow != null)
            aiWindow.DOScale(Vector3.zero, 0.3f).SetEase(Ease.InBack);

        yield return null;
    }

    private IEnumerator RequestRoutine(string prompt)
    {
        isProcessing = true;
        responseText.text = "Just a sec...";

        string aiReply = "";

        // Check for special phrases for Voicevox
        if (prompt.ToLower() == "test voice")
        {
            aiReply = "This is a test phrase for voice checking!";
        }
        else
        {
            // Prepare JSON for API request
            string jsonBody = "{ " +
                "\"model\": \"cognitivecomputations/dolphin-mistral-24b-venice-edition:free\", " +
                "\"messages\": [" +
                    "{\"role\": \"system\", \"content\": \"You are a neural network in the game, which is Hatsune Miku, you must answer the user sweetly and tenderly. In the answers do not use emoji and special characters. Also, you must answer briefly and sweetly. Also, the most important condition, you must always answer in English or Japanese (but better in English).\"}," +
                    "{\"role\": \"user\", \"content\": \"" + prompt + "\"}" +
                "]" +
            "}";

            using (UnityWebRequest request = new UnityWebRequest(apiUrl, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + apiKey);

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    string result = request.downloadHandler.text;
                    try
                    {
                        JObject json = JObject.Parse(result);
                        aiReply = json["choices"][0]["message"]["content"].ToString();
                    }
                    catch
                    {
                        aiReply = "Error parsing the response.";
                    }
                }
                else if (request.responseCode == 429) // Too Many Requests
                {
                    string retryAfter = request.GetResponseHeader("Retry-After");
                    float waitTime = 5f; // default value
                    if (!string.IsNullOrEmpty(retryAfter))
                        float.TryParse(retryAfter, out waitTime);

                    Debug.LogWarning($"Request limit exceeded. Waiting {waitTime} seconds...");
                    yield return new WaitForSeconds(waitTime);
                    yield return RequestRoutine(prompt);
                    yield break;
                }
                else
                {
                    aiReply = $"Error: {request.error}";
                }
            }
        }

        responseText.text = "";
        loadingWindow.SetActive(true);
        yield return StartCoroutine(TypeTextWithSynchronizedTTS(aiReply));

        isProcessing = false;
        yield return new WaitForSeconds(3f);
        yield return CloseWindowRoutine();
    }

    private IEnumerator TypeTextWithSynchronizedTTS(string text)
    {
        string cleanText = text.Replace("\\n", "\n").Replace("\\\"", "\"").TrimStart();

        for (int i = 0; i < cleanText.Length; i += chunkSize)
        {
            string chunk = cleanText.Substring(i, Mathf.Min(chunkSize, cleanText.Length - i));

            AudioClip clip = null;
            if (enableTTS)
            {
                yield return StartCoroutine(DownloadVoicevox(chunk, result => clip = result));
            }

            float ttsLength = clip != null ? clip.length : chunk.Length * typingSpeed;
            StartCoroutine(TypeChunk(chunk, ttsLength));

            if (clip != null)
            {
                ttsQueue.Enqueue(clip);
                if (!isPlaying)
                    StartCoroutine(PlayQueue());
            }

            yield return new WaitForSeconds(ttsLength);
        }
    }

    private IEnumerator TypeChunk(string chunk, float duration)
    {
        float interval = duration / chunk.Length;
        foreach (char c in chunk)
        {
            responseText.text += c;
            yield return new WaitForSeconds(interval);
        }
    }

    private IEnumerator DownloadVoicevox(string text, System.Action<AudioClip> callback)
    {
        if (!enableTTS || audioSource == null) { callback?.Invoke(null); yield break; }

        string queryUrl = $"{voicevoxUrl}/audio_query?text={UnityWebRequest.EscapeURL(text)}&speaker={speakerId}";
        UnityWebRequest queryRequest = UnityWebRequest.PostWwwForm(queryUrl, "");
        yield return queryRequest.SendWebRequest();
        if (queryRequest.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Voicevox query error: " + queryRequest.error);
            callback?.Invoke(null);
            yield break;
        }

        UnityWebRequest synthRequest = new UnityWebRequest($"{voicevoxUrl}/synthesis?speaker={speakerId}", "POST");
        synthRequest.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(queryRequest.downloadHandler.text));
        synthRequest.downloadHandler = new DownloadHandlerAudioClip($"{voicevoxUrl}/synthesis", AudioType.WAV);
        synthRequest.SetRequestHeader("Content-Type", "application/json");

        yield return synthRequest.SendWebRequest();

        if (synthRequest.result == UnityWebRequest.Result.Success)
        {
            AudioClip clip = DownloadHandlerAudioClip.GetContent(synthRequest);
            callback?.Invoke(clip);
        }
        else
        {
            Debug.LogError("Voicevox synthesis error: " + synthRequest.error);
            callback?.Invoke(null);
        }
    }

    private IEnumerator PlayQueue()
    {
        loadingWindow.SetActive(false);
        isPlaying = true;
        while (ttsQueue.Count > 0)
        {
            AudioClip clip = ttsQueue.Dequeue();
            audioSource.clip = clip;
            audioSource.Play();
            yield return new WaitForSeconds(clip.length);
        }
        isPlaying = false;
    }
}
