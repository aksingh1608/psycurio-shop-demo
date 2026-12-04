using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Shopkeeper small talk from the Anthropic Messages API (POST /v1/messages). Sends only shop
    /// state (manner, queue size, event, item name). Any error, an empty answer or no answer
    /// within the timeout (2.5 s by default) gives the scripted line instead. Replies are clamped
    /// to <see cref="MaxWords"/> words. Request content and the key are never logged.
    /// </summary>
    public sealed class AnthropicDialogueProvider : IDialogueProvider
    {
        public const string Endpoint = "https://api.anthropic.com/v1/messages";
        public const string ApiVersion = "2026-10-21";
        public const string DefaultModel = "claude-haiku-5-5";
        public const int MaxWords = 20;
        public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(2.5);

        private readonly IHttpClient http;
        private readonly string apiKey;
        private readonly string model;
        private readonly TimeSpan timeout;
        private readonly IDialogueProvider fallback;

        public AnthropicDialogueProvider(IHttpClient http, string apiKey, string model = DefaultModel,
            TimeSpan? timeout = null, IDialogueProvider fallback = null)
        {
            this.http = http ?? throw new ArgumentNullException(nameof(http));
            this.apiKey = string.IsNullOrWhiteSpace(apiKey) ? throw new ArgumentException("No API key.", nameof(apiKey)) : apiKey;
            this.model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
            this.timeout = timeout ?? DefaultTimeout;
            this.fallback = fallback ?? new ScriptedDialogueProvider();
        }

        public async Task<DialogueLine> GetLineAsync(DialogueContext context, CancellationToken cancel = default)
        {
            Task<HttpResult> request;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            try
            {
                // Started synchronously, on the caller's thread.
                request = http.PostJsonAsync(Endpoint, Headers(apiKey), BuildRequestJson(model, context), limit.Token);
            }
            catch (Exception)
            {
                return await fallback.GetLineAsync(context, cancel).ConfigureAwait(false);
            }

            Task first = await Task.WhenAny(request, Task.Delay(timeout, cancel)).ConfigureAwait(false);
            if (first != request || request.IsFaulted || request.IsCanceled)
            {
                limit.Cancel();
                _ = request.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                return await fallback.GetLineAsync(context, cancel).ConfigureAwait(false);
            }

            HttpResult result = request.Result;
            string text = result.Status == 200 ? Clamp(ParseText(result.Body)) : null;
            if (string.IsNullOrEmpty(text)) return await fallback.GetLineAsync(context, cancel).ConfigureAwait(false);
            return new DialogueLine(text, DialogueLine.Ai);
        }

        public static IReadOnlyDictionary<string, string> Headers(string key) => new Dictionary<string, string>
        {
            ["x-api-key"] = key,
            ["anthropic-version"] = ApiVersion,
            ["content-type"] = "application/json",
        };

        public static string SystemPrompt(DialogueContext context)
        {
            string manner = context.Manner switch
            {
                ShopkeeperManner.Neutral => "Neutral: polite but brief and matter-of-fact",
                ShopkeeperManner.Impatient => "Impatient: curt and in a hurry",
                _ => "Friendly: warm and welcoming",
            };
            string queue = context.QueueSize == 0
                ? "Nobody is waiting in line."
                : $"{context.QueueSize} other customer{(context.QueueSize == 1 ? " is" : "s are")} waiting in line behind them.";
            return "You are the shopkeeper of a small supermarket in a short practice scene. " +
                   "Say one short line out loud to the customer at your counter.\n" +
                   $"Your manner: {manner}. {queue}\n" +
                   $"Rules: English only. At most {MaxWords} words. Stay in the shopkeeper role. " +
                   "Never mention prices, totals or the receipt. Never ask about health or feelings and never give advice. " +
                   "No stage directions, no quotation marks.";
        }

        public static string UserMessage(DialogueContext context)
        {
            switch (context.Event)
            {
                case DialogueEvent.Welcome: return "The customer has just walked in. Greet them.";
                case DialogueEvent.Hello: return "The customer says hello to you. Answer with a bit of small talk.";
                case DialogueEvent.ItemAdded: return $"The customer puts this on your counter: {context.ItemName}. React briefly.";
                case DialogueEvent.CounterFull: return "Your counter is full and the customer tries to add one more item. Say so briefly.";
                default: return "The customer has paid and you have packed their things. Say goodbye.";
            }
        }

        [Serializable] private class Message { public string role; public string content; }
        [Serializable] private class Request { public string model; public int max_tokens; public string system; public Message[] messages; }
        [Serializable] private class Block { public string type; public string text; }
        [Serializable] private class Response { public Block[] content; }

        public static string BuildRequestJson(string model, DialogueContext context) => JsonUtility.ToJson(new Request
        {
            model = model,
            max_tokens = 60,
            system = SystemPrompt(context),
            messages = new[] { new Message { role = "user", content = UserMessage(context) } },
        });

        /// <summary>The text blocks of a Messages API response, or null.</summary>
        public static string ParseText(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                Response r = JsonUtility.FromJson<Response>(json);
                if (r?.content == null) return null;
                return string.Concat(r.content.Where(b => b != null && b.type == "text").Select(b => b.text));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>One clean line of at most <see cref="MaxWords"/> words: no stage directions, quotes or line breaks.</summary>
        public static string Clamp(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = Regex.Replace(text, @"\*[^*]*\*", " ");
            text = text.Replace("\"", "").Replace("“", "").Replace("”", "");
            string[] words = text.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return null;
            var sb = new StringBuilder(string.Join(" ", words.Take(MaxWords)));
            if (words.Length > MaxWords)
            {
                while (sb.Length > 0 && ",;:-".IndexOf(sb[sb.Length - 1]) >= 0) sb.Length--;
                if (".!?".IndexOf(sb[sb.Length - 1]) < 0) sb.Append('.');
            }
            return sb.ToString();
        }
    }
}
