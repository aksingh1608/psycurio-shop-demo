# PsyCurio Shop Demo 🛒

_Placeholder: one-line summary._

![Demo](docs/demo.gif)

---

## Part 1: Core task

_Placeholder: short introduction to the core task._

### Brief checklist

| Requirement from the brief | Status | Where / how |
|---|---|---|
| Latest Unity LTS | _TBD_ | _TBD_ |
| Universal Render Pipeline | _TBD_ | _TBD_ |
| Android build target | _TBD_ | _TBD_ |
| Playable in the editor | _TBD_ | _TBD_ |
| Fixed camera | _TBD_ | _TBD_ |
| Mouse only | _TBD_ | _TBD_ |
| Shelf with items | _TBD_ | _TBD_ |
| Counter with only a cash register | _TBD_ | _TBD_ |
| Mixamo person standing idle | _TBD_ | _TBD_ |
| Click item: copy goes to the counter, up to 5 | _TBD_ | _TBD_ |
| Click the person: wave | _TBD_ | _TBD_ |
| Click the register: speech balloon with items and price | _TBD_ | _TBD_ |
| Additional tasks | _TBD_ | _TBD_ |
| Git, step by step commits | _TBD_ | _TBD_ |

### How to run

1. Open the project in **Unity 6.3 LTS** (6000.3.17f1).
2. Open `Assets/Scenes/ShopScene.unity`.
3. Press **Play**.

### Controls

- **Hover** an item: tooltip with name and price
- **Click a shelf item**: a copy flies onto the counter (max 5)
- **Click an item on the counter**: removes it
- **Click the shopkeeper**: she waves and says hi
- **Click the register or Checkout**: itemized receipt and the question *"Shall I pack everything up for you?"*
- **Yes, pack it up!**: final receipt, wave, the counter clears
- **Reset Counter**: clears the cart

### Improvements after the June review

| Feedback | Change |
|---|---|
| Prices barely readable | Compact bold price labels on white plates + hover tooltips with name and price |
| Presentation/camera | New diagonal camera composition; shelf rebuilt as furniture with side panels; side walls and baseboards enclose the room |
| Wave animation cut off | Animator transition exit time corrected so the wave plays through fully |
| Speech text too close to the head | Speech bubble repositioned and given a solid readable background |
| Receipt as itemized list | Per-line quantities and prices with the total at the end |
| Automatic checkout was surprising | Replaced with an explicit two-step confirmation ("Shall I pack everything up?" → "Yes, pack it up!") plus a Reset option |
| Removing items from the cart | Counter items are clickable to remove, with tooltip affordance |
| Bubble should react to state changes | The receipt is live: it refreshes immediately on every cart change |

_Placeholder: what round 3 improved._

![Default view](docs/screens/core/wide.png)

![Receipt view](docs/screens/core/wide_receipt.png)

## Part 2: Exposure Lab, beyond the brief

_Placeholder: what the Exposure Lab is, how to open `Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity`, the therapist panel, SUDS, queue pressure, shopkeeper manner, session summary and CSV._

![Therapist panel, queue pressure 3](docs/screens/exposure-lab/panel_queue3.png)

![SUDS prompt](docs/screens/exposure-lab/suds.png)

![Session summary](docs/screens/exposure-lab/summary.png)

## Project structure and the dependency rule

_Placeholder: folder overview (`Assets/Scripts`, `Assets/Tests`, `Assets/ExposureLab`), the rule that core never references the Exposure Lab, and the core extension points it uses._

## Tests, Android build, performance

_Placeholder: test counts and how to run them, Android build command and APK size, performance numbers._

## Credits

_Placeholder. Asset sources and licenses: [CREDITS.md](CREDITS.md)._

## AI disclosure

_Placeholder._
