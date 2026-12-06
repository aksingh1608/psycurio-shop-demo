# PsyCurio Shop Demo

A small Unity shop for the PsyCurio test task, playable with the mouse in the editor, plus a separate Exposure Lab layer that lets a therapist run a supermarket exposure session on top of it.

![Demo: shopping, receipt, a SUDS rating and the goodbye, first without and then with a queue](docs/demo.gif)

_Recorded in the Exposure Lab scene during development, with the therapist panel closed. The "Reset Counter" button visible on an empty counter in this recording has since been fixed; the core PlayMode smoke test checks that it stays hidden._

---

## The task I was given

PsyCurio asked me to build a small interactive shop in Unity:

- the latest Unity LTS with the Universal Render Pipeline, Android (.apk) as the build target, but playable in the editor;
- a fixed camera and mouse input only;
- a shelf with items, a counter with nothing on it except a cash register, and a person from Mixamo standing idle behind it;
- clicking an item puts a copy of it on the counter, up to 5 items;
- clicking the person makes them wave;
- clicking the register shows a speech balloon with the items and the price;
- one additional task of my choice;
- the project in Git with step-by-step commits.

Their email added two things that shaped my priorities: usability and UX come first, and AI tools are allowed as long as I say how I used them (see [How I worked with AI](#how-i-worked-with-ai)).

## Part 1: What I built for the task (core)

The core task lives in `Assets/Scenes/ShopScene.unity`, `Assets/Scripts` and `Assets/Tests` and does not depend on anything in Part 2.

| Requirement from the brief | How it is met |
|---|---|
| Latest Unity LTS | Unity 6.3 LTS (6000.3.17f1) |
| Universal Render Pipeline | URP 17.3 with a mobile renderer asset (`Assets/Settings/Mobile_RPAsset.asset`) |
| Android build target | IL2CPP, ARM64; the batch build succeeds (see [Android build](#android-build)) |
| Playable in the editor | Open `ShopScene` and press Play; no XR packages needed |
| Fixed camera | One Main Camera that never moves |
| Mouse only | Unity Input System; `ClickManager` raycasts hover and left clicks |
| Shelf with items | A gondola shelf with four clickable products (apple, water, cereal box, can) on the eye-level tier, with price strips |
| Counter with only a cash register | The register is the only object on the counter (belt and divider are part of the counter) |
| Mixamo person standing idle | The shopkeeper behind the counter with the Mixamo Idle animation |
| Click an item: a copy goes to the counter, up to 5 | `ShopManager.TryBuy` copies the item into the next of 5 counter slots; duplicates are allowed |
| Click the person: wave | `Shopkeeper.OnClicked` plays the Mixamo wave and she says hi |
| Click the register: speech balloon with items and price | An itemized receipt with line prices and the total in the speech bubble |
| One additional task | Three: effects, tests and a visual pass, see below |
| Git, step-by-step commits | Small commits with descriptive messages; `git log --oneline` reads as the history |

![Default view](docs/screens/core/wide.png)

![Receipt view](docs/screens/core/wide_receipt.png)

### Additional tasks I chose

**Effects.** A bought item flies from the shelf to its counter slot on an arc with a spin, a particle burst plays when it lands, and there is a whoosh during the flight and a pop on landing and on removal (CC0 sounds by Kenney).

**Tests.** The cart and checkout logic is plain C# without engine references (`PsyCurio.Shop`, `Assets/Scripts/Core/`), so I could test it directly: 49 EditMode tests for the cart, the German price format, when Checkout and Reset are shown, the shopkeeper's lines and the shop activity rule. A PlayMode smoke test plays the whole brief in the real scene, and any warning or error logged on the way fails it. I added that smoke test after the `v3-core` tag, so it lives on `main`; it uses only core code and passes with `Assets/ExposureLab/` deleted.

**Visual pass.** I turned the grey box into a small German supermarket with a mobile headset budget in mind: CC0 PBR materials, a gondola shelf with filler goods, a checkout with belt and register, baked lighting with probes, and fictional product brands. Gameplay did not change. Every scene change is code in `Assets/Scripts/Editor/VisualPass*.cs`, so it can be reviewed and rerun (`Tools > PsyCurio > Apply Visual Pass`); running it twice gives an identical scene file.

### Review feedback from June and what I changed

| Feedback | Change |
|---|---|
| Prices barely readable | Compact bold price labels on white plates, plus hover tooltips with name and price |
| Presentation and camera | A new diagonal camera composition; the shelf rebuilt as furniture; walls and baseboards enclose the room |
| Wave animation cut off | The animator transition's exit time is corrected, so the wave plays through |
| Speech text too close to the head | The bubble sits beside her head on a solid, readable plate with a tail |
| Receipt as an itemized list | Per-line quantities and prices with the total at the end |
| Automatic checkout was surprising | An explicit two-step confirmation ("Shall I pack everything up for you?", then "Yes, pack it up!") plus Reset |
| Removing items from the cart | Counter items are clickable to remove, with a tooltip |
| Bubble should react to changes | The receipt refreshes on every cart change |

Since then I also moved every price through one helper (`Money.Format`, German format such as `3,00 €`), made Checkout a green primary button and Reset a secondary one, both hidden while the counter is empty (Reset's scene reference had been lost in June), extracted the cart into the tested `Cart` class, and replaced the sounds with CC0 ones so every asset has a known license.

### How to run

1. Clone the repository and open the folder in **Unity 6.3 LTS** (6000.3.17f1) via Unity Hub.
2. Open `Assets/Scenes/ShopScene.unity`.
3. Press **Play**. The shopkeeper greets you with a wave.

### Controls

- **Hover** an item: a tooltip with its name and price
- **Click a shelf item**: a copy flies onto the counter (max 5, duplicates allowed)
- **Click an item on the counter**: removes it
- **Click the shopkeeper**: she waves and says hi
- **Click the register or Checkout**: an itemized receipt and "Shall I pack everything up for you?"
- **Yes, pack it up!**: the final receipt, a wave, and the counter clears
- **Reset Counter**: clears the cart

### Android build

`File > Build Profiles > Android > Build`, or in batch mode:

```
<Unity> -batchmode -quit -projectPath . -executeMethod BuildScript.BuildAndroid -logFile -
```

This writes `Builds/Android/PsyCurioShop.apk` (IL2CPP, ARM64, 56.7 MB with both scenes) and logs its size. `ShopScene` is scene 0, so the APK starts the core task. I have not installed it on a device; the brief asks for mouse use in the editor.

---

## Part 2: Beyond the brief, the Exposure Lab

**Why.** PsyCurio's social phobia module includes a supermarket situation. I wanted to see how this shop could support an exposure session that a therapist controls, so I built a separate layer on top of the core shop. It is a prototype of therapist tooling, not a treatment.

**What it adds.** A therapist panel on the left (the `T` key or the top-left button). Every control explains itself on hover. While the panel is open the shop is drawn to the right of it (a split operator view), so the panel never hides the shelf and everything stays clickable.

- **Queue pressure**: 0 to 3 customers wait in line behind the user, each in a different outfit.
- **Shopkeeper manner**: Friendly, Neutral or Impatient lines (text only; prices and the receipt stay the same).
- **SUDS ratings**: "How tense do you feel right now?" on a 0 to 100 slider, after each purchase before the goodbye, on demand ("Ask SUDS now") or on an optional timer (off by default). The prompt waits for a calm moment: nothing flying, no receipt open, no wave.
- **Graded exposure suggestions**: from the SUDS ratings at the current level, the panel suggests one step on the intensity ladder (queue 0 to 3, then manner Neutral and Impatient) and says why. A step up needs 3 ratings at the current level, all below 30. Any single rating above 70 suggests a step down at once (safety first). The therapist presses Apply or Dismiss; nothing changes on its own.
- **Session log and CSV**: items, checkouts, hesitation before checkout, SUDS with the stressors at that moment, suggestions shown, applied and dismissed, and every setting change.
- **Session summary and chart**: on "End session", a summary with SUDS over time, the ladder level as a step line and markers where a suggestion was applied. The chart is also saved as a PNG next to the CSV.
- **Optional AI dialogue** (off by default): greetings, small talk and short reactions from Claude, written for the current manner and queue. Prices and the receipt stay in code.
- **Exploratory attention**: the share of hover time on the shelf, the counter and register, the shopkeeper and the queue, as a stand-in for gaze in VR.
- **Optional spoken lines** (off by default): the shopkeeper's lines read by the system voice on desktop.

**How to open it.** Open `Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity` and press Play. The scene only holds the lab module; it loads the unchanged core `ShopScene` and attaches to it. The scene is generated by `Tools > PsyCurio > Exposure Lab > Build Lab Scene`, so it cannot drift from the core scene.

<p>
  <img src="docs/screens/lab-panel-play-mode.png" width="49%" alt="The therapist panel in Play mode: queue 1, SUDS timer 3 min, voice on, no API key">
  <img src="docs/screens/exposure-lab/panel_queue3.png" width="49%" alt="Therapist panel with queue pressure 3 and a step-up suggestion, shop drawn to the right of it">
</p>

_Left: my screenshot from Play mode, taken before the split operator view; the panel no longer covers the shelf. Right: a render of the current split view, with the shop drawn to the right of the panel._

![SUDS prompt](docs/screens/exposure-lab/suds.png)

![Session summary with chart](docs/screens/exposure-lab/summary.png)

### Limitations, honestly

- It is a prototype of therapist tooling. I make no clinical claims, and the summary says so.
- The thresholds (30, 70, 3 ratings) and the ladder are placeholders in `Assets/ExposureLab/Settings/ExposureRules.asset`, not clinically validated values.
- Mouse hover is not gaze. The attention numbers are exploratory and labelled that way.
- The waiting customers reuse the shopkeeper's Mixamo model with different outfits.
- The AI dialogue is optional and off by default. Without a key, on any error or with a reply slower than 2.5 s, the scripted line is used.
- Privacy by design: no names or personal data, a random session ID, files stay on the device. The AI request carries only shop state (manner, queue size, the event and an item name), never the session ID, SUDS ratings or anything the user typed. The log records whether a line came from the AI or the script, never its text.

### Known issues

- Grainy halos around the shelf edges and ceiling lamps are visible in the editor's Game view (see the screenshot above); I have not investigated them yet.

### Optional AI dialogue setup

The lab works fully without a key. To try it, give the editor an Anthropic API key in one of two ways, start Unity, and press "AI dialogue" in the therapist panel:

- the environment variable `ANTHROPIC_API_KEY`, or
- a file `~/.config/psycurio-shop/anthropic_key` containing only the key.

The key is never stored in the project, the scene or a log. The model is a setting on the ExposureLab object (default `claude-haiku-5-5`).

---

## Architecture and the separation rule

```
Assets/Scenes/ShopScene.unity         core scene, scene 0 in Build Settings
Assets/Scripts/                       core runtime (PsyCurio.Shop.Runtime)
Assets/Scripts/Core/                  plain C# cart, money, lines, activity (PsyCurio.Shop)
Assets/Scripts/Editor/                visual pass, preview capture, UI layout check, scene stats, build script
Assets/Tests/EditMode/                core unit tests
Assets/Tests/PlayMode/                core smoke test
Assets/ExposureLab/                   everything of Part 2
    Scenes/ShopScene_ExposureLab.unity    generated lab scene (scene 1)
    Scripts/                              PsyCurio.ExposureLab
    Editor/                               lab scene installer, lab preview capture
    Tests/                                PsyCurio.ExposureLab.Tests (EditMode)
    Tests/PlayMode/                       lab smoke test
    Settings/ExposureRules.asset          suggestion thresholds and ladder
Tools/                                Python helpers for generated textures (labels, red apple, outfits)
docs/                                 demo GIF and preview images
```

**The rule: core never references the Exposure Lab.** The lab only uses neutral extension points of the shop, which the shop itself does not need: events on `ShopManager` (item added or removed, checkout opened, confirmed or cancelled, counter cleared), an optional `ICheckoutGate` between a confirmed purchase and the goodbye, a replaceable `ShopkeeperLines` set, `ClickManager.WorldInputBlocked`, and `ShopManager.IsIdle` with `ShopManager.Activity.Spoke`. With nothing registered, "Yes, pack it up!" goes straight to the thank-you, wave and counter clear, as in June.

I check this by deleting `Assets/ExposureLab/` in a fresh clone: the project still compiles, the core EditMode tests and the core PlayMode smoke test pass, `ShopScene` loads without missing scripts and the Android build succeeds.

## Quality

### Tests

| Assembly | Mode | Tests | Covers |
|---|---|---|---|
| `PsyCurio.Shop.Tests.EditMode` (core) | EditMode | 49 | cart, German prices, button visibility, shopkeeper lines, shop activity |
| `PsyCurio.ExposureLab.Tests` | EditMode | 66 | session log and CSV, manner lines, graded exposure engine, chart data, AI dialogue with a fake HTTP client, attention tally, spoken text |
| `PsyCurio.Shop.Tests.PlayMode` (core) | PlayMode | 1 | the whole brief in `ShopScene`: welcome, prices, buying, removing, full counter, receipt, pack up, Reset |
| `PsyCurio.ExposureLab.Tests.PlayMode` | PlayMode | 1 | the lab scene through its panel: split view with a click on every shelf item, queue pressure, SUDS at checkout and on request, suggestion applied, manner, End session with CSV, chart and summary |

That is 115 EditMode and 2 PlayMode tests. The two smoke tests fail on any warning, error or exception logged while they run, not only on failed assertions. Run everything with **Window > General > Test Runner** (EditMode and PlayMode tabs, Run All), or:

```
<Unity> -batchmode -projectPath . -runTests -testPlatform EditMode -testResults ./TestResults/editmode.xml -logFile -
<Unity> -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults ./TestResults/playmode.xml -logFile -
```

### Layout checks at 1080p and 720p

`Tools > PsyCurio > Capture Review Screens (1080p and 720p)` (and the same entry under Exposure Lab) renders every preview view at 1920x1080 and 1280x720 into `docs/screens/tmp/` and reports text that does not fit its box, UI past the screen edge, content spilling out of its panel, overlapping UI, and clickable shop objects hidden under UI or outside the camera's view. I look at the renders as well; the check catches what is easy to miss by eye at the second resolution. It is how I found that the therapist panel covered part of the hint bar and three of the four shelf items.

### Android build and performance for mobile VR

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

## How I worked with AI

I used **Claude** for planning: analyzing the brief and the June review feedback, prioritizing, deciding the scope (the core task first, the extras kept in a separate layer) and writing precise task specs for each step.

I used **Claude Code** in the terminal to implement from those specs: C# scripts, tests and editor scripts, and the verification around them. That meant batch-mode test runs, Android builds, fresh-clone and delete-the-lab checks, and rendered preview images that it inspected before I opened the editor.

I directed the work, reviewed and tested every result in the editor, and made the design decisions.

What made me faster, concretely:

- **Verification after every step.** Tests, the build and the separation check ran in batch mode after each change, so problems showed up in the step that caused them, not at the end.
- **Editor scripts instead of manual scene edits.** The visual pass and the lab scene installer are idempotent code. A change is a reviewable diff, and rerunning them gives the same scene.
- **Previews checked before I opened the editor.** Rendered images at two resolutions and the layout check caught overlaps and clipped text early, so my time in the editor went into judging the experience.

## Tools and libraries

- Unity 6.3 LTS (6000.3.17f1) with URP 17.3, the Input System, TextMeshPro (uGUI) and the Unity Test Framework (EditMode and PlayMode)
- Mixamo for the character and its animations
- Poly Haven for CC0 textures and the apple model
- Kenney for CC0 sound effects
- Anthropic Messages API with Claude Haiku, optional, for the AI dialogue
- The operating system's text-to-speech (spd-say or espeak-ng on Linux, say on macOS, PowerShell on Windows), optional
- Python 3 with Pillow and numpy for the generated product labels, the red apple texture and the customer outfits (`Tools/`)
- ffmpeg for the demo GIF
- Git and GitHub
- Claude and Claude Code

## Credits and license

- Character and animations: [Mixamo](https://www.mixamo.com) (Adobe)
- Textures and the apple model: [Poly Haven](https://polyhaven.com) (CC0)
- Sound effects: [Kenney](https://www.kenney.nl) (CC0)
- Fonts: Liberation Sans (TextMesh Pro default) and Noto Sans for the generated labels, both SIL Open Font License
- Product brands in the scene are fictional

Every asset with its source and license is in [CREDITS.md](CREDITS.md). My own code is under the MIT license ([LICENSE](LICENSE)); third-party assets keep their own licenses.

---

**Aryan Kumar Singh (AK)** · [GitHub](https://github.com/aksingh1608) · [Portfolio](https://aryankumarsingh.dev)
