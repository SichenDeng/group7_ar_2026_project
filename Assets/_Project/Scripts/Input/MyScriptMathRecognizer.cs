using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace ARFunctionLab
{
    /// <summary>Recognizes math ink as LaTeX. The callback receives (succeeded, LaTeX or error message).</summary>
    public interface IMathInkRecognizer
    {
        void Recognize(IReadOnlyList<List<Vector2>> strokes, Action<bool, string> done);
    }

    /// <summary>MyScript Cloud iink batch recognition for the Math content type.</summary>
    public sealed class MyScriptMathRecognizer : IMathInkRecognizer
    {
        public const string Endpoint = "https://cloud.myscript.com/api/v4.0/iink/batch";
        public const string KeysResource = "MyScriptKeys";
        private const float SymbolPixels = 60f;
        private const float Margin = 20f;
        private const int TimeoutSeconds = 10;

        [Serializable]
        private sealed class Keys
        {
            public string applicationKey;
            public string hmacKey;
        }

        private readonly string applicationKey;
        private readonly string hmacKey;

        public MyScriptMathRecognizer(string applicationKey, string hmacKey)
        {
            this.applicationKey = applicationKey;
            this.hmacKey = hmacKey;
        }

        /// <summary>Reads Resources/MyScriptKeys.json. Returns null when the keys are absent, so recognition stays offline.</summary>
        public static MyScriptMathRecognizer LoadFromResources()
        {
            var asset = Resources.Load<TextAsset>(KeysResource);
            if (asset == null) return null;
            Keys keys;
            try { keys = JsonUtility.FromJson<Keys>(asset.text); }
            catch (ArgumentException) { return null; }
            if (keys == null || string.IsNullOrWhiteSpace(keys.applicationKey) || string.IsNullOrWhiteSpace(keys.hmacKey))
                return null;
            return new MyScriptMathRecognizer(keys.applicationKey.Trim(), keys.hmacKey.Trim());
        }

        public void Recognize(IReadOnlyList<List<Vector2>> strokes, Action<bool, string> done)
        {
            string body = BuildRequestBody(strokes);
            if (body == null)
            {
                done(false, "Write an equation first.");
                return;
            }

            var request = new UnityWebRequest(Endpoint, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds
            };
            request.SetRequestHeader("Accept", "application/x-latex");
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("applicationKey", applicationKey);
            request.SetRequestHeader("hmac", Sign(body, applicationKey, hmacKey));
            request.SendWebRequest().completed += _ =>
            {
                bool ok = request.result == UnityWebRequest.Result.Success && request.responseCode == 200;
                string text = ok ? request.downloadHandler.text.Trim() : Describe(request);
                request.Dispose();
                done(ok, text);
            };
        }

        private static string Describe(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.ConnectionError)
                return request.error != null && request.error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Online recognition timed out."
                    : "No network connection for online recognition.";
            long code = request.responseCode;
            if (code == 401 || code == 403) return "MyScript rejected the keys or the monthly quota is used up.";
            if (code == 429) return "MyScript is rate limiting requests. Try again shortly.";
            return "Online recognition failed (HTTP " + code + ").";
        }

        /// <summary>MyScript's request signature: HMAC-SHA512 of the body, keyed by applicationKey + hmacKey, as lowercase hex.</summary>
        public static string Sign(string body, string applicationKey, string hmacKey)
        {
            using (var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(applicationKey + hmacKey)))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
                var hex = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }

        /// <summary>
        /// Builds the batch request. Ink arrives with y up in any unit (metres on the board, pixels on the pad).
        /// It is flipped to y down and scaled so a typical symbol is about 60 px at 96 DPI.
        /// </summary>
        public static string BuildRequestBody(IReadOnlyList<List<Vector2>> strokes)
        {
            if (strokes == null) return null;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            var sizes = new List<float>();
            foreach (List<Vector2> stroke in strokes)
            {
                if (stroke == null || stroke.Count == 0) continue;
                float sx0 = float.MaxValue, sy0 = float.MaxValue, sx1 = float.MinValue, sy1 = float.MinValue;
                foreach (Vector2 p in stroke)
                {
                    sx0 = Mathf.Min(sx0, p.x); sx1 = Mathf.Max(sx1, p.x);
                    sy0 = Mathf.Min(sy0, p.y); sy1 = Mathf.Max(sy1, p.y);
                }
                sizes.Add(Mathf.Max(sx1 - sx0, sy1 - sy0));
                minX = Mathf.Min(minX, sx0); maxX = Mathf.Max(maxX, sx1);
                minY = Mathf.Min(minY, sy0); maxY = Mathf.Max(maxY, sy1);
            }
            if (sizes.Count == 0) return null;
            sizes.Sort();
            float typical = sizes[sizes.Count / 2];
            if (typical <= 1e-6f) typical = Mathf.Max(maxX - minX, maxY - minY);
            float scale = typical > 1e-6f ? SymbolPixels / typical : 1f;

            var json = new StringBuilder(4096);
            json.Append("{\"configuration\":{\"math\":{\"solver\":{\"enable\":false},\"mimeTypes\":[\"application/x-latex\"]}},");
            json.Append("\"xDPI\":96,\"yDPI\":96,\"contentType\":\"Math\",");
            json.Append("\"width\":").Append(Number((maxX - minX) * scale + 2 * Margin));
            json.Append(",\"height\":").Append(Number((maxY - minY) * scale + 2 * Margin));
            json.Append(",\"strokeGroups\":[{\"strokes\":[");
            bool firstStroke = true;
            int time = 0;
            foreach (List<Vector2> stroke in strokes)
            {
                if (stroke == null || stroke.Count == 0) continue;
                if (!firstStroke) json.Append(',');
                firstStroke = false;
                var xs = new StringBuilder();
                var ys = new StringBuilder();
                var ts = new StringBuilder();
                for (int i = 0; i < stroke.Count; i++)
                {
                    if (i > 0) { xs.Append(','); ys.Append(','); ts.Append(','); }
                    xs.Append(Number((stroke[i].x - minX) * scale + Margin));
                    ys.Append(Number((maxY - stroke[i].y) * scale + Margin));
                    ts.Append(time);
                    time += 10;
                }
                time += 300;
                json.Append("{\"x\":[").Append(xs).Append("],\"y\":[").Append(ys)
                    .Append("],\"t\":[").Append(ts).Append("],\"pointerType\":\"PEN\"}");
            }
            json.Append("]}]}");
            return json.ToString();
        }

        private static string Number(float value)
        {
            return Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
