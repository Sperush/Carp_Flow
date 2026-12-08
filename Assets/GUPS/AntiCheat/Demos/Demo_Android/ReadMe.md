# Demo - Android Checks

Phone games are often changed and shared outside the store. Someone can repack the app, swap the signature, or install a cheat tool next to it. This demo is a small jump-and-run that can notice those things, or skip the checks.

## What you play

Start at the title screen. The dialog asks you to play **Without Anti-Cheat** or **With Anti-Cheat**. Then pick a level. Collect coins, avoid spikes and the yellow enemy, and reach the flag. Arrow keys or the on-screen buttons move you. Space or the on-screen button jumps. On an older Unity project the arrow keys and space still work.

## The two choices

The checks look at the app and the device. They do not change the score.

- **Without Anti-Cheat.** The checks stay off. You can collect coins, finish a level, and double jump.
- **With Anti-Cheat.** A failed check can turn one of those off:
  - Cheat or root apps installed on the device turn off coin pickup.
  - A changed app (the package hash does not match) turns off the goal. This check fails unless you point it at a server that knows the hash of your build. It gives up after 30 seconds.
  - A wrong signing certificate turns off the double jump, so some levels get harder.

The title screen shows a message when one of those reactions runs.

## Try it

1. Press play and choose **Without Anti-Cheat**. Start a level. Coins, the goal, and the double jump all work.
2. Play again and choose **With Anti-Cheat**. If a check fails, the matching action turns off and the title screen says why. On a normal editor play, the package-hash check is the one that usually fails, because there is no server hash yet.

## Legal

The demo uses parts of the github repository: https://github.com/angelotadres/RunAndJump

The repository is under the following license:

The MIT License (MIT)

Copyright (c) 2015 Angelo Tadres

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

Also the repository credits the following artists:

Part of the art and sounds used on this demo are from Bevouliin (https://opengameart.org/users/bevouliin) and Kenney (https://opengameart.org/users/kenney).
