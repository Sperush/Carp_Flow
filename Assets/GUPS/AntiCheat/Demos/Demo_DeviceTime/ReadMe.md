# Demo - Protected Device Time

Some games give a daily reward by checking the date on the device. A player can open the system settings, move the date forward, and claim the reward early. This demo shows a calendar and a reward that either trust that date, or ignore a later change.

## What you see

A month calendar, a digital clock, and a **Claim reward** button. The reward becomes ready one day after you press play.

A dialog asks you to continue **Without Anti-Cheat** or **With Anti-Cheat**. That choice loads one clock script. Open `CheatAbleDeviceTime` and `ProtectedDeviceTime` next to each other. The only difference is the time they read. The scene does not move the date by itself. You change it in the operating system, then come back to the game.

This demo does not use the internet. Protected time remembers the device time from the moment play starts, then keeps counting real seconds from there. In a finished game, turn **Use Internet Time** on so that start time comes from a server instead. A changed device date cannot fake a server time.

## The two choices

- **Without Anti-Cheat.** The calendar and the reward use the device date (`DateTime.UtcNow`). Move the date forward by a day, come back, and the highlighted day jumps with it. The reward can be claimed, because the game believes that day has arrived.
- **With Anti-Cheat.** They use protected UTC (`ProtectedTime.UtcNow`). That clock does not follow a date you change after the game has started, so the highlighted day stays put and the reward stays locked. When you return to the game, it compares the device clock with the time that really passed. If they do not match, a warning appears. The protected clock still shows the real day.

## Try it

1. Press play and choose **Without Anti-Cheat**. Set the device date one day ahead, then switch back to the game. The calendar shows that new day, and **Claim reward** turns on.
2. Play again and choose **With Anti-Cheat**. Change the date the same way and switch back. The calendar stays on the real day, the reward stays locked, and the warning message appears.
