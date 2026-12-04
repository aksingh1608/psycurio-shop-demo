using System;
using System.Collections.Generic;
using System.Threading;
using PsyCurio.Shop;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Optional AI dialogue for the shopkeeper (off by default). Lines for the greeting, small
    /// talk, full counter and goodbye are fetched ahead of time for the current manner and queue
    /// and swapped into <see cref="Shopkeeper.Lines"/>, so nothing ever waits for the network: until
    /// an AI line has arrived, the scripted line is used. Item reactions are requested when the
    /// item lands and said only if they arrive in time. Prices, receipt and totals stay in the
    /// shop's code. Each spoken line is logged with its source (ai or script), never its content.
    /// </summary>
    public class DialogueDirector : MonoBehaviour
    {
        private const string CounterFullHint = "Remove an item, reset, or check out.";
        private static readonly DialogueEvent[] Prefetched =
            { DialogueEvent.Welcome, DialogueEvent.Hello, DialogueEvent.CounterFull, DialogueEvent.Goodbye };

        private ExposureModule module;
        private IDialogueProvider provider;
        private readonly Dictionary<DialogueEvent, string> aiLines = new();
        private CancellationTokenSource fetches;
        private CancellationTokenSource reaction;
        private string pendingReactionText;
        private int generation;

        /// <summary>True when an API key was found (the toggle is usable).</summary>
        public bool Available => provider != null;
        public bool Enabled { get; private set; }
        public string Model { get; private set; }

        public event Action Changed;

        public void Init(ExposureModule owner, string model)
        {
            module = owner;
            Model = string.IsNullOrWhiteSpace(model) ? AnthropicDialogueProvider.DefaultModel : model;
            string key = ApiKeySource.Find();
            if (key != null && Application.platform != RuntimePlatform.Android)
                provider = new AnthropicDialogueProvider(new UnityHttpClient(), key, Model);

            module.StressorsChanged += Refresh;
            if (module.Shop != null)
            {
                module.Shop.Activity.Spoke += OnSpoke;
                module.Shop.ItemAdded += OnItemAdded;
            }
        }

        public void SetEnabled(bool on)
        {
            if (on && !Available) return;
            if (on == Enabled) return;
            Enabled = on;
            module.Logger.Log?.LogSetting("ai_dialogue", on ? "on" : "off");
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>The manner's lines with the AI lines that have arrived for the current context.</summary>
        public ShopkeeperLines Compose(ShopkeeperLines scripted)
        {
            if (!Enabled || aiLines.Count == 0) return scripted;
            string Ai(DialogueEvent e, string fallback) => aiLines.TryGetValue(e, out string t) ? t : fallback;
            string full = aiLines.TryGetValue(DialogueEvent.CounterFull, out string f) ? f + "\n" + CounterFullHint : scripted.CounterFull;
            return new ShopkeeperLines(Ai(DialogueEvent.Welcome, scripted.Welcome), Ai(DialogueEvent.Hello, scripted.Hello),
                full, scripted.NothingPicked, scripted.Cleared, scripted.EmptyAgain, scripted.PackQuestion,
                Ai(DialogueEvent.Goodbye, scripted.Goodbye));
        }

        /// <summary>Context changed (manner, queue, toggle): back to scripted lines, then fetch new ones.</summary>
        private void Refresh()
        {
            generation++;
            fetches?.Cancel();
            reaction?.Cancel();
            aiLines.Clear();
            module.ApplyLines();
            if (!Enabled) return;
            fetches = new CancellationTokenSource();
            foreach (DialogueEvent e in Prefetched) Fetch(e, fetches.Token);
        }

        private DialogueContext Context(DialogueEvent e, string item = null) =>
            new DialogueContext(e, module.Manner, module.QueueLevel, item);

        private async void Fetch(DialogueEvent e, CancellationToken cancel)
        {
            int gen = generation;
            DialogueLine line;
            try { line = await provider.GetLineAsync(Context(e), cancel); }
            catch (Exception) { return; }
            if (this == null || gen != generation || !Enabled || cancel.IsCancellationRequested) return;
            if (line.Source != DialogueLine.Ai || string.IsNullOrEmpty(line.Text)) return; // keep the scripted line
            aiLines[e] = line.Text;
            module.ApplyLines();
        }

        private async void OnItemAdded(CartItem item)
        {
            if (!Enabled) return;
            reaction?.Cancel();
            reaction = new CancellationTokenSource();
            CancellationToken cancel = reaction.Token;
            int gen = generation;
            DialogueLine line;
            try { line = await provider.GetLineAsync(Context(DialogueEvent.ItemAdded, item.Name), cancel); }
            catch (Exception) { return; }
            if (this == null || gen != generation || cancel.IsCancellationRequested) return;
            if (line.Source != DialogueLine.Ai || string.IsNullOrEmpty(line.Text)) return;
            // Only while browsing: never over the receipt question or the full counter message.
            Cart cart = module.Shop.Cart;
            if (cart.State != CheckoutState.Shopping || cart.IsFull) return;
            pendingReactionText = line.Text;
            module.Shop.Shopkeeper.Speak(line.Text, 2.5f);
        }

        /// <summary>Logs which kind of line was said and where it came from. Uses the next AI
        /// line of that kind afterwards, so small talk does not repeat.</summary>
        private void OnSpoke(string text)
        {
            if (module.Logger.Log == null || module.Shop.Shopkeeper == null) return;
            if (text == pendingReactionText)
            {
                pendingReactionText = null;
                module.Logger.Log.LogShopkeeperLine("item_added", DialogueLine.Ai);
                return;
            }
            ShopkeeperLines lines = module.Shop.Shopkeeper.Lines;
            (string kind, DialogueEvent? e) = Classify(text, lines);
            bool ai = e.HasValue && aiLines.TryGetValue(e.Value, out string t) &&
                      (text == t || text.EndsWith(t) || text.StartsWith(t));
            module.Logger.Log.LogShopkeeperLine(kind, ai ? DialogueLine.Ai : DialogueLine.Script);
            if (ai && Enabled && fetches != null)
            {
                aiLines.Remove(e.Value);
                Fetch(e.Value, fetches.Token);
            }
        }

        private static (string, DialogueEvent?) Classify(string text, ShopkeeperLines lines)
        {
            if (text == lines.Welcome) return ("welcome", DialogueEvent.Welcome);
            if (text == lines.Hello) return ("hello", DialogueEvent.Hello);
            if (text == lines.CounterFull) return ("counter_full", DialogueEvent.CounterFull);
            if (text.EndsWith(lines.Goodbye)) return ("goodbye", DialogueEvent.Goodbye);
            if (text.EndsWith(lines.PackQuestion)) return ("receipt", null);
            if (text == lines.NothingPicked) return ("nothing_picked", null);
            if (text == lines.Cleared) return ("cleared", null);
            if (text == lines.EmptyAgain) return ("empty_again", null);
            return ("other", null);
        }

        private void OnDestroy()
        {
            fetches?.Cancel();
            reaction?.Cancel();
            if (module != null && module.Shop != null)
            {
                module.Shop.Activity.Spoke -= OnSpoke;
                module.Shop.ItemAdded -= OnItemAdded;
            }
        }
    }
}
