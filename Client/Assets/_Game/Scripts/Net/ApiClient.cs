using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Leidian.Net
{
    [Serializable]
    public class ApiEnvelope<T>
    {
        public int code;
        public string message;
        public T data;
    }

    /// <summary>
    /// HTTPS JSON client with JWT auth, automatic idempotency req_id header, and exponential retry (F0.8).
    /// </summary>
    public sealed class ApiClient : MonoBehaviour
    {
        [SerializeField] private string baseUrl = "http://127.0.0.1:8080/api/v1";
        [SerializeField] private int maxRetries = 3;
        [SerializeField] private float timeoutSec = 8f;

        private string _jwtToken;

        public void SetToken(string token)
        {
            _jwtToken = token;
        }

        public void PostJson(string path, string jsonBody, Action<bool, long, string> onDone, string customReqId = null)
        {
            string reqId = string.IsNullOrEmpty(customReqId) ? Guid.NewGuid().ToString("N") : customReqId;
            StartCoroutine(SendWithRetry("POST", path, jsonBody, reqId, onDone));
        }

        public void Get(string path, Action<bool, long, string> onDone)
        {
            string reqId = Guid.NewGuid().ToString("N");
            StartCoroutine(SendWithRetry("GET", path, null, reqId, onDone));
        }

        private IEnumerator SendWithRetry(string method, string path, string body, string reqId, Action<bool, long, string> onDone)
        {
            int attempt = 0;
            while (attempt <= maxRetries)
            {
                using (UnityWebRequest req = new UnityWebRequest(baseUrl + path, method))
                {
                    req.timeout = Mathf.CeilToInt(timeoutSec);
                    req.downloadHandler = new DownloadHandlerBuffer();
                    if (!string.IsNullOrEmpty(body))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(body);
                        req.uploadHandler = new UploadHandlerRaw(bytes);
                        req.SetRequestHeader("Content-Type", "application/json");
                    }
                    req.SetRequestHeader("X-Req-Id", reqId);
                    if (!string.IsNullOrEmpty(_jwtToken))
                    {
                        req.SetRequestHeader("Authorization", "Bearer " + _jwtToken);
                    }

                    yield return req.SendWebRequest();

                    bool transportOk = req.result == UnityWebRequest.Result.Success;
                    long status = req.responseCode;
                    string text = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;

                    // Retry on network errors or 5xx server failures using same reqId (idempotent!)
                    if (transportOk && status >= 200 && status < 300)
                    {
                        if (onDone != null) onDone(true, status, text);
                        yield break;
                    }

                    bool shouldRetry = !transportOk || status >= 500 || status == 408 || status == 429;
                    if (!shouldRetry || attempt == maxRetries)
                    {
                        if (onDone != null) onDone(false, status, string.IsNullOrEmpty(text) ? req.error : text);
                        yield break;
                    }
                }

                attempt++;
                float backoff = Mathf.Pow(2f, attempt - 1) * 0.5f;
                yield return new WaitForSecondsRealtime(backoff);
            }
        }
    }
}
