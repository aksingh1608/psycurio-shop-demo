# PsyCurio Shop Demo 🛒

A small interactive Unity shop for the PsyCurio test task: pick items from a shelf, manage the cart on the counter, talk to the shopkeeper and check out, with a fixed camera and the mouse, playable in the Unity editor. On top of it, kept separate, an Exposure Lab where a therapist controls a supermarket exposure session.

![Demo of the core task](docs/demo.gif)

_The GIF is a placeholder until I record the demo._

---

## Part 1: Core task

This is the task as briefed, revised after the June review. It lives in `Assets/Scenes/ShopScene.unity`, `Assets/Scripts` and `Assets/Tests` and does not depend on anything in Part 2.

### Brief checklist

| Requirement from the brief | Status | How |
|---|---|---|
| Latest Unity LTS | Done | Unity 6.3 LTS (6000.3.17f1) |
| Universal Render Pipeline | Done | URP 17.3 with a mobile renderer asset (`Assets/Settings/Mobile_RPAsset.asset`) |
| Android build target | Done | IL2CPP, ARM64; the batch build succeeds (see [Android build](#android-build)) |
| Playable in the editor | Done | Open `ShopScene` and press Play; no XR packages |
| Fixed camera | Done | One Main Camera that never moves |
| Mouse only | Done | Unity Input System; `ClickManager` raycasts hover and left clicks |
| Shelf with items | Done | A gondola shelf with four clickable products (apple, water, cereal box, can) on the eye-level tier, price strips below |
| Counter with only a cash register | Done | The register is the only object on the counter (belt and divider are part of the counter) |
| Mixamo person standing idle | Done | Shopkeeper behind the counter with the Mixamo Idle animation |
| Click item: copy goes to the counter, up to 5 | Done | `ShopManager.TryBuy` copies the item into the next of 5 counter slots; duplicates allowed |
| Click the person: wave | Done | `Shopkeeper.OnClicked` plays the Mixamo wave and she says hi |
| Click the register: speech balloon with items and price | Done | Itemized receipt with line prices and the total in the speech bubble |
| Additional tasks | Done | Effects, unit tests and a visual pass, see below |
| Git, step by step commits | Done | Small commits with descriptive messages; `git log --oneline` reads as the history |

### Additional tasks I chose

**Effects.** A bought item flies from the shelf to its counter slot on an arc with a spin, a particle burst plays when it lands, and there is a whoosh during the flight and a pop on landing and removal (CC0 sounds by Kenney).

**Unit tests.** The cart and checkout logic is plain C# without engine references (`PsyCurio.Shop`, `Assets/Scripts/Core/`), so I could test it directly: 49 EditMode tests for the cart, the German price format, when Checkout and Reset are shown, the shopkeeper's lines and the shop activity rule. A PlayMode smoke test then plays the whole brief in the real scene, and any warning or error logged on the way fails it. I added this smoke test after the `v3-core` tag, so it lives on `main`; it uses only core code and passes with `Assets/ExposureLab/` deleted. How to run them: [Tests](#tests).

**Visual pass.** I turned the grey box into a small German supermarket with a mobile headset budget in mind: CC0 PBR materials, a gondola shelf with filler goods, a checkout with belt and register, baked lighting with probes, and fictional product brands. Gameplay did not change. Every scene change is code in `Assets/Scripts/Editor/VisualPass*.cs`, so it can be reviewed and rerun (`Tools > PsyCurio > Apply Visual Pass`); running it twice gives an identical scene file.

![Default view](docs/screens/core/wide.png)

![Receipt view](docs/screens/core/wide_receipt.png)

### Improvements after the June review

| Feedback | Change |
|---|---|
| Prices barely readable | Compact bold price labels on white plates, plus hover tooltips with name and price |
| Presentation and camera | New diagonal camera composition; the shelf rebuilt as furniture; walls and baseboards enclose the room |
| Wave animation cut off | Animator transition exit time corrected, so the wave plays through |
| Speech text too close to the head | The bubble sits beside her head on a solid, readable plate with a tail |
| Receipt as an itemized list | Per-line quantities and prices with the total at the end |
| Automatic checkout was surprising | An explicit two-step confirmation ("Shall I pack everything up for you?", then "Yes, pack it up!") plus Reset |
| Removing items from the cart | Counter items are clickable to remove, with a tooltip |
| Bubble should react to changes | The receipt refreshes on every cart change |

Since then I also moved every price through one helper (`Money.Format`, German format such as `3,00 €`), made Checkout a green primary button and Reset a secondary one (both hidden while the counter is empty; Reset's scene reference had been lost in June), extracted the cart into the tested `Cart` class and replaced the sounds with CC0 ones so every asset has a known license.

### How to run

1. Clone the repository and open the folder in **Unity 6.3 LTS** (6000.3.17f1) via Unity Hub.
2. Open `Assets/Scenes/ShopScene.unity`.
3. Press **Play**. The shopkeeper greets you with a wave.

### Controls

- **Hover** an item: tooltip with its name and price
- **Click a shelf item**: a copy flies onto the counter (max 5, duplicates allowed)
- **Click an item on the counter**: removes it
- **Click the shopkeeper**: she waves and says hi
- **Click the register or Checkout**: itemized receipt and *"Shall I pack everything up for you?"*
- **Yes, pack it up!**: final receipt, a wave, and the counter clears
- **Reset Counter**: clears the cart

### Android build

`File > Build Profiles > Android > Build`, or in batch mode:

```
<Unity> -batchmode -quit -projectPath . -executeMethod BuildScript.BuildAndroid -logFile -
```

This writes `Builds/Android/PsyCurioShop.apk` (IL2CPP, ARM64, about 57 MB) and logs its size. `ShopScene` is scene 0, so the APK starts the core task. I have not installed it on a device; the brief asks for mouse use in the editor.

---

## Part 2: Exposure Lab, beyond the brief

**Why.** PsyCurio's social phobia module includes a supermarket situation. I wanted to see how this shop could support an exposure session that a therapist controls, so I built a separate layer on top of the core shop. It is a prototype of therapist tooling, not a treatment.

**What it adds** (therapist panel on the left, `T` or the top-left button; every control explains itself on hover):

- **Queue pressure**: 0 to 3 customers wait in line behind the user, each in a different outfit.
- **Shopkeeper manner**: Friendly, Neutral or Impatient lines (text only).
- **SUDS**: "How tense do you feel right now?" on a 0 to 100 slider, after each purchase, on demand ("Ask SUDS now") or on an optional timer (off by default). The prompt waits for a calm moment.
- **Session log and CSV**: items, checkouts, hesitation before checkout, SUDS with the stressors at that moment, every setting change. The CSV is written on this device only, under a random session ID.
- **Graded exposure suggestions**: from the SUDS ratings at the current level, the panel suggests one step up or down the intensity ladder (queue 0 to 3, then manner Neutral and Impatient), with the reason. The therapist applies or dismisses it; nothing changes automatically. Rules: safety first, any single rating above 70 suggests a step down at once and wins; a step up needs 3 ratings at the current level, all below 30; never past either end; a level change starts counting again.
- **Session summary and chart**: on "End session", a summary with SUDS over time, the ladder level as a step line and markers where a suggestion was applied. The chart is also saved as a PNG next to the CSV.
- **Optional AI dialogue** (off by default): greetings, small talk and short reactions from Claude, written for the current manner and queue. Prices and the receipt stay in code.
- **Exploratory attention**: share of hover time on the shelf, counter and register, shopkeeper and queue, as a stand-in for gaze in VR.
- **Optional spoken lines** (off by default): the shopkeeper's lines with the system voice on desktop.

**How to open it.** Open `Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity` and press Play. The scene only holds the lab module; it loads the unchanged core `ShopScene` and attaches to it. The scene is generated by `Tools > PsyCurio > Exposure Lab > Build Lab Scene`, so it cannot drift from the core scene.

![Demo of the Exposure Lab](docs/demo-exposure-lab.gif)

_The GIF is a placeholder until I record the demo._

![Therapist panel with queue pressure 3 and a suggestion](docs/screens/exposure-lab/panel_queue3.png)

![SUDS prompt](docs/screens/exposure-lab/suds.png)

![Session summary with chart](docs/screens/exposure-lab/summary.png)

**Limitations.**

- It is a prototype of therapist tooling. I make no clinical claims, and the summary says so.
- The thresholds (30, 70, 3 ratings) and the ladder are placeholders in `Assets/ExposureLab/Settings/ExposureRules.asset`, not clinically validated values.
- Mouse hover is not gaze. The attention numbers are exploratory and labelled that way.
- The AI dialogue is optional and off by default. Without a key, or on any error or a reply slower than 2.5 s, the scripted lines are used.
- Privacy by design: no names or personal data, a random session ID, files stay on the device. The AI request carries only shop state (manner, queue size, the event and an item name), never the session ID, SUDS ratings or anything the user typed. The log records whether a line came from the AI or the script, never its text.

### How to enable AI dialogue (optional)

The demo works fully without a key. To try it, give the editor an Anthropic API key in one of two ways and press "AI dialogue" in the therapist panel:

- the environment variable `ANTHROPIC_API_KEY`, or
- a file `~/.config/psycurio-shop/anthropic_key` containing only the key.

The key is never stored in the project, the scene or a log. The model is a setting on the ExposureLab object (default `claude-haiku-5-5`).

---

## Project structure and the dependency rule

```
Assets/Scenes/ShopScene.unity         core scene, scene 0 in Build Settings
Assets/Scripts/                       core runtime (PsyCurio.Shop.Runtime)
Assets/Scripts/Core/                  plain C# cart, money, lines, activity (PsyCurio.Shop)
Assets/Scripts/Editor/                visual pass, preview capture, scene stats, build script
Assets/Tests/EditMode/                core unit tests
Assets/Tests/PlayMode/                core smoke test
Assets/ExposureLab/                   everything of Part 2
    Scenes/ShopScene_ExposureLab.unity    generated lab scene (scene 1)
    Scripts/                              PsyCurio.ExposureLab
    Editor/                               lab scene installer, lab preview capture
    Tests/                                PsyCurio.ExposureLab.Tests (EditMode)
    Tests/PlayMode/                       lab smoke test
    Settings/ExposureRules.asset          suggestion thresholds and ladder
docs/screens/core, docs/screens/exposure-lab   preview renders
```

**The rule: core never references the Exposure Lab.** The lab only uses neutral extension points of the shop, which the shop itself does not need: events on `ShopManager` (item added or removed, checkout opened, confirmed or cancelled, counter cleared), an optional `ICheckoutGate` between a confirmed purchase and the goodbye, a replaceable `ShopkeeperLines` set, `ClickManager.WorldInputBlocked`, and `ShopManager.IsIdle` with `ShopManager.Activity.Spoke`. With nothing registered, "Yes, pack it up!" goes straight to the thank-you, wave and counter clear, as in June.

I check this by deleting `Assets/ExposureLab/` in a fresh clone: the project still compiles, the core EditMode tests and the core PlayMode smoke test pass, `ShopScene` loads without missing scripts and the Android build succeeds.

## Tests

| Assembly | Mode | Tests | Covers |
|---|---|---|---|
| `PsyCurio.Shop.Tests.EditMode` (core) | EditMode | 49 | cart, German prices, button visibility, shopkeeper lines, shop activity |
| `PsyCurio.ExposureLab.Tests` | EditMode | 66 | session log and CSV, manner lines, graded exposure engine, chart data, AI dialogue with a fake HTTP client, attention tally, spoken text |
| `PsyCurio.Shop.Tests.PlayMode` (core) | PlayMode | 1 | the whole brief in `ShopScene`: welcome, prices, buying, removing, full counter, receipt, pack up, Reset |
| `PsyCurio.ExposureLab.Tests.PlayMode` | PlayMode | 1 | the lab scene through its panel: queue pressure, SUDS at checkout and on request, suggestion applied, manner, End session with CSV, chart and summary |

The two smoke tests fail on any warning, error or exception logged while they run, not only on failed assertions. Run everything with **Window > General > Test Runner** (EditMode and PlayMode tabs, Run All), or:

```
<Unity> -batchmode -projectPath . -runTests -testPlatform EditMode -testResults ./TestResults/editmode.xml -logFile -
<Unity> -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults ./TestResults/playmode.xml -logFile -
```

**UI layout check.** `Tools > PsyCurio > Capture Review Screens (1080p and 720p)` (and the same entry under Exposure Lab) renders every preview view at 1920x1080 and 1280x720 into `docs/screens/tmp/` and reports text that does not fit its box, UI past the screen edge, content spilling out of its panel and overlapping UI. I look at the renders as well; the check catches what is easy to miss by eye at the second resolution.

## Performance for mobile VR

From `Tools > PsyCurio > Log Scene Stats` (an editor estimate, not a device measurement) and the batch Android build:

| | |
|---|---|
| Android APK (IL2CPP, ARM64, both scenes) | 56.7 MB |
| Triangles in ShopScene | 134,104 |
| of which the Mixamo shopkeeper | 53,460 |
| Renderers | 205 |
| Draw calls, estimate after static batching (without text and UI) | 84 |
| Textures in use, Android memory estimate (ASTC 6x6) | 29, 20.5 MB |
| Lightmaps | one 1024 x 1024 |

Static decoration uses static batching and lightmaps, generated materials use GPU instancing, and small props are lit by light probes. The shopkeeper is the largest single cost. In the lab every waiting customer is another instance of the same character, so queue pressure 3 roughly adds three shopkeepers' worth of triangles; a lower-detail mesh would be the first step for a headset.

## Credits

- Character and animations: [Mixamo](https://www.mixamo.com) (Adobe)
- Textures and the apple model: [Poly Haven](https://polyhaven.com) (CC0)
- Sound effects: [Kenney](https://www.kenney.nl) (CC0)
- Fonts: Liberation Sans (TextMesh Pro default) and Noto Sans for the generated labels, both SIL Open Font License
- Product brands in the scene are fictional

Every asset with its source and license: [CREDITS.md](CREDITS.md). My own code is under the MIT license ([LICENSE](LICENSE)); third-party assets keep their own licenses.

## AI disclosure

I used Claude via Claude Code for drafting C# scripts, tests, editor scripts and documentation, iterating with rendered previews. I directed the work, reviewed and tested everything in the editor and made the design decisions.

---

**Aryan Kumar Singh (AK)** · [GitHub](https://github.com/aksingh1608) · [Portfolio](https://aryankumarsingh.dev)
