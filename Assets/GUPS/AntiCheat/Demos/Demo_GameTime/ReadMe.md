# Demo - Protected Game Time

Unity moves the game by asking how long the last frame took (`Time.deltaTime`). A speed hack makes Unity think each frame lasted longer than it really did, so the clock, cooldowns, and movement all run too fast. This demo is a clock you can watch while that happens.

## What you see

An analog clock. It starts at 12:00:00 and stays there until you pick a mode. Use a speed-hack tool from outside the game like Cheat-Engine, to speed / slow down the hand.

A dialog asks you to continue **Without Anti-Cheat** or **With Anti-Cheat**. One choice uses Unity default deltaTime, the other the protected deltaTime. Open `CheatAbleGameTime` and `ProtectedGameTime` next to each other.

## The two choices

- **Without Anti-Cheat.** The hands use Unity's normal frame time. A speed hack keeps them spinning fast. No warning appears, because the detectors stay off on this path. The sped-up time is the time the clock uses.
- **With Anti-Cheat.** The hands use protected frame time (`ProtectedTime.deltaTime`). The monitor compares Unity's clock against a kernel reference clock: a background thread that blocks in direct OS waits of a fixed interval and counts its wake-ups. A speed hack can scale every time value the process reads, but it cannot change how long the kernel really blocks a thread. Protected time is corrected by the measured speed factor and held to the reference clock, so the hands return to real speed and do not jump forward when the hack factor changes. They keep the time already shown. The warning follows once a window of recent reports (about 2.5 seconds) mostly agrees, repeats for every window that still shows the hack, and clears once a window looks normal again. Slowing the game down is caught the same way as speeding it up.

## Try it

1. Press play and choose **Without Anti-Cheat**. Turn on a speed hack. The hands spin faster, and no warning appears.
2. Play again and choose **With Anti-Cheat**. Use the same speed hack. The hands return to real speed; a few seconds later the warning appears. Turn the hack off and the warnings stop. Change the factor, or turn it on again, and the hands stay at real speed without jumping forward.
