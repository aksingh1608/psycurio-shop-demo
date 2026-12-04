using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PsyCurio.ExposureLab
{
    /// <summary>Moments the shopkeeper may say something generated. Prices and the receipt are never among them.</summary>
    public enum DialogueEvent { Welcome, Hello, ItemAdded, CounterFull, Goodbye }

    /// <summary>
    /// Everything a dialogue provider gets to know: shop state only. There is deliberately no
    /// field for a session ID, SUDS ratings or anything the user typed.
    /// </summary>
    public readonly struct DialogueContext
    {
        public readonly DialogueEvent Event;
        public readonly ShopkeeperManner Manner;
        public readonly int QueueSize;
        /// <summary>Item name for <see cref="DialogueEvent.ItemAdded"/>, otherwise null.</summary>
        public readonly string ItemName;

        public DialogueContext(DialogueEvent dialogueEvent, ShopkeeperManner manner, int queueSize, string itemName = null)
        {
            Event = dialogueEvent;
            Manner = manner;
            QueueSize = queueSize;
            ItemName = itemName;
        }
    }

    public readonly struct DialogueLine
    {
        public const string Ai = "ai";
        public const string Script = "script";

        /// <summary>The line, or null when there is nothing to say.</summary>
        public readonly string Text;
        /// <summary>"ai" or "script".</summary>
        public readonly string Source;

        public DialogueLine(string text, string source)
        {
            Text = text;
            Source = source;
        }
    }

    public interface IDialogueProvider
    {
        Task<DialogueLine> GetLineAsync(DialogueContext context, CancellationToken cancel = default);
    }

    /// <summary>The fixed lines of the manner. No scripted reaction to an added item (the shop has none).</summary>
    public sealed class ScriptedDialogueProvider : IDialogueProvider
    {
        public Task<DialogueLine> GetLineAsync(DialogueContext context, CancellationToken cancel = default) =>
            Task.FromResult(new DialogueLine(Line(context), DialogueLine.Script));

        public static string Line(DialogueContext context)
        {
            PsyCurio.Shop.ShopkeeperLines lines = MannerLines.For(context.Manner);
            switch (context.Event)
            {
                case DialogueEvent.Welcome: return lines.Welcome;
                case DialogueEvent.Hello: return lines.Hello;
                case DialogueEvent.CounterFull: return lines.CounterFull;
                case DialogueEvent.Goodbye: return lines.Goodbye;
                default: return null;
            }
        }
    }

    public readonly struct HttpResult
    {
        public readonly int Status;
        public readonly string Body;

        public HttpResult(int status, string body)
        {
            Status = status;
            Body = body;
        }
    }

    /// <summary>Minimal HTTP for the dialogue provider, so tests can use a fake.</summary>
    public interface IHttpClient
    {
        /// <summary>Starts the request on the calling thread (UnityWebRequest needs the main thread).</summary>
        Task<HttpResult> PostJsonAsync(string url, IReadOnlyDictionary<string, string> headers, string body,
            CancellationToken cancel);
    }

    /// <summary>
    /// Finds the Anthropic API key: the ANTHROPIC_API_KEY environment variable, else the file
    /// ~/.config/psycurio-shop/anthropic_key. The key is never stored in the project, the scene or
    /// a log; callers only learn whether one exists and pass it on to the request header.
    /// </summary>
    public static class ApiKeySource
    {
        public const string EnvVar = "ANTHROPIC_API_KEY";
        public static readonly string RelativeFile = Path.Combine(".config", "psycurio-shop", "anthropic_key");

        public static string Find() => Find(Environment.GetEnvironmentVariable,
            path => File.Exists(path) ? File.ReadAllText(path) : null,
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        public static string Find(Func<string, string> env, Func<string, string> readFile, string home)
        {
            string key = env?.Invoke(EnvVar);
            if (string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(home))
            {
                try { key = readFile?.Invoke(Path.Combine(home, RelativeFile)); }
                catch (Exception) { key = null; }
            }
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim();
        }
    }
}
