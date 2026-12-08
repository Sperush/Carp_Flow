# Demo - Protected Input

An auto clicker, a macro pad, or a driver can press a button much faster than a person. This demo is a two-target shooting gallery. Without Anti-Cheat the demo reads the button normally. With Anti-Cheat the demo rate-limits the allowed clicks and flags the player if he pressed too fast.

## What you see

The demo shows that you can use protected input for local multi-devices.

Player 1 shoots with the left mouse button or space. Player 2 shoots with the A / Cross button on a gamepad. Each hit leaves a mark.

The panel in the lower right is an example auto clicker. It presses a virtual gamepad's A button at a rate you choose, through the same input path a real auto clicker would use.

The HUD above each target shows what the anti-cheat sees for that button: presses, hits, the fastest rate, and a cooldown bar. Full means the button may fire. It empties on a shot and refills. Graphics are from the [Shooting Gallery pack](https://kenney.nl/assets/shooting-gallery) by Kenney (CC0).

## The two choices

After you press play, a dialog pops up, it decides which shooting script will be used for the players. 

Choosing without Anti-Cheat loads the `CheatAbleTargetFire`. Choosing with Anti-Cheat loads the `ProtectedTargetFire`. Look into both source codes to see how the protected input applies.

- **Without Anti-Cheat.** `CheatAbleTargetFire` uses the normal button check. Every press scores, including a 40-clicks-per-second auto clicker.
- **With Anti-Cheat.** `ProtectedTargetFire` uses `ProtectedInput`. A button can score at most 10 (customizeable) hits per second. A press that arrives early is kept and fires when the short cooldown ends, so the bar turns yellow and the status says a press is waiting. If the rate stays around 30 (customizeable) per second or more, that button is flagged. The target turns red and stops scoring.

## Try it

1. Press play and choose **Without Anti-Cheat**. Start the auto clicker at 40 clicks per second. Player 2 scores every click. No warning appears. You can still shoot Player 1 with the mouse.
2. Play again and choose **With Anti-Cheat**. Click as fast as you can on Player 1. Hits follow your clicks, but the cooldown bar dips on every shot. Then start the auto clicker at 40 clicks per second on Player 2. Within a second that target turns red, stops scoring, and the warning appears. Player 1 is still fine. Stop the clicker and, after a few seconds, Player 2 can score again. The warning stays on screen.
