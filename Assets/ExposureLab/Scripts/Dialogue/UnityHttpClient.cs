using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace PsyCurio.ExposureLab
{
    /// <summary>IHttpClient on UnityWebRequest. Call from the main thread.</summary>
    public sealed class UnityHttpClient : IHttpClient
    {
        public Task<HttpResult> PostJsonAsync(string url, IReadOnlyDictionary<string, string> headers, string body,
            CancellationToken cancel)
        {
            var done = new TaskCompletionSource<HttpResult>();
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 10,
            };
            foreach (var h in headers) request.SetRequestHeader(h.Key, h.Value);

            SynchronizationContext main = SynchronizationContext.Current;
            UnityWebRequestAsyncOperation op = request.SendWebRequest();
            op.completed += _ =>
            {
                done.TrySetResult(new HttpResult((int)request.responseCode, request.downloadHandler?.text));
                request.Dispose();
            };
            if (cancel.CanBeCanceled)
                cancel.Register(() =>
                {
                    done.TrySetCanceled();
                    // Abort on the main thread; completed then disposes the request.
                    if (main != null) main.Post(_ => { try { if (!op.isDone) request.Abort(); } catch (System.Exception) { } }, null);
                });
            return done.Task;
        }
    }
}
