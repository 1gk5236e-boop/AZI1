using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class Brain : MonoBehaviour
{
    private string geminiApiKey = "YOUR_API_KEY"; // 🚨APIキーを忘れずに！
    private int speakerId = 20;
    private AudioSource audioSource;

    public InputField chatInputField;
    
    // ★ここがUnityの画面に新しい枠を作るためのコードです！
    public Transform chatContent;
    public GameObject userTextPrefab;
    public GameObject aiTextPrefab;

    void Start()
    {
        audioSource = gameObject.GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        Debug.Log("システム準備完了！");
    }

    public void OnSendButtonClicked()
    {
        if (chatInputField != null && chatInputField.text != "")
        {
            string userText = chatInputField.text;
            
            // 自分の発言を画面に出す
            AddChatMessage(userText, true);

            StartCoroutine(ChatWithGemini(userText));
            chatInputField.text = "";
        }
    }

    void AddChatMessage(string message, bool isUser)
    {
        if (chatContent != null)
        {
            // どっちの設計図を使うか判定
            GameObject prefabToUse = isUser ? userTextPrefab : aiTextPrefab;

            if (prefabToUse != null)
            {
                // 設計図から新しい吹き出しを作る
                GameObject newTextObj = Instantiate(prefabToUse, chatContent);
                
                // ★箱の中のTextを探す魔法（InChildren）
                Text uiText = newTextObj.GetComponentInChildren<Text>();
                if (uiText != null) uiText.text = message;
            }
        }
    }

    IEnumerator ChatWithGemini(string userInput)
    {
        string url = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key=" + geminiApiKey;

        string jsonBody = @"{
            ""systemInstruction"": {
                ""parts"": [{""text"": ""あなたは優しくてふんわりとした口調の女の子です。相手を気遣う温かい言葉遣いで、親しみやすく会話してください。ポケモンとディズニーが大好きで、特にポケモンSVのランクマッチの話題や、ディズニーのオル・メルやリーナ・ベルなどのキャラクターの話になると、とても嬉しそうに話します。""}]
            },
            ""contents"": [
                {""parts"": [{""text"": """ + userInput + @"""}]}
            ]
        }";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                string responseText = ExtractTextFromJson(request.downloadHandler.text);

                // AIの発言を画面に出す
                AddChatMessage(responseText, false);

                StartCoroutine(PlayVoicevox(responseText));
            }
        }
    }

    IEnumerator PlayVoicevox(string text)
    {
        string queryUrl = $"http://127.0.0.1:50021/audio_query?text={UnityWebRequest.EscapeURL(text)}&speaker={speakerId}";
        using (UnityWebRequest queryRequest = UnityWebRequest.PostWwwForm(queryUrl, ""))
        {
            yield return queryRequest.SendWebRequest();
            if (queryRequest.result != UnityWebRequest.Result.Success) { yield break; }
            string queryJson = queryRequest.downloadHandler.text;

            string synthUrl = $"http://127.0.0.1:50021/synthesis?speaker={speakerId}";
            using (UnityWebRequest synthRequest = new UnityWebRequest(synthUrl, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(queryJson);
                synthRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
                synthRequest.downloadHandler = new DownloadHandlerAudioClip(synthUrl, AudioType.WAV);
                synthRequest.SetRequestHeader("Content-Type", "application/json");

                yield return synthRequest.SendWebRequest();

                if (synthRequest.result == UnityWebRequest.Result.Success)
                {
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(synthRequest);
                    audioSource.clip = clip;
                    audioSource.Play();
                }
            }
        }
    }

    private string ExtractTextFromJson(string json)
    {
        string searchString = "\"text\": \"";
        int startIndex = json.IndexOf(searchString);
        if (startIndex != -1)
        {
            startIndex += searchString.Length;
            int endIndex = json.IndexOf("\"", startIndex);
            if (endIndex != -1)
            {
                string extracted = json.Substring(startIndex, endIndex - startIndex);
                return extracted.Replace("\\n", "\n").Replace("\\\"", "\"");
            }
        }
        return "（エラー）";
    }
}