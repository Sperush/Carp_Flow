# Demo - Protected Coins

A score can be one number, which is easy to change, or a chain of the values that were added. The chain remembers the order and notices when a value in that list is rewritten.

## What you play

Catch coins for 10 points. Move with A and D. Jump with W. On an older Unity project those same keys still work.

When the scene starts, a dialog asks you to play **Without Anti-Cheat** or **With Anti-Cheat**. That choice loads one score script. Open `CheatAbleCoinLedger` and `ProtectedCoinLedger` next to each other. The Tamper and Validate buttons call whichever script was loaded.

## The two choices

- **Without Anti-Cheat.** The score is a normal number. Catch a coin, then press **Tamper**. The label changes to the new number. Validate says it still matches, because there is nothing to check. No warning appears.
- **With Anti-Cheat.** The score is a protected chain (`SummedDataChain`). Press **Tamper** and it rewrites the last value in that chain. The label stays on the real score. A warning appears, and fake coins show up. Touching a fake coin costs 10 points.

## Try it

1. Press play and choose **Without Anti-Cheat**. Catch a coin so the score is 10. Press **Tamper**. The label shows a different number.
2. Play again and choose **With Anti-Cheat**. Catch a coin, then press **Tamper**. The score does not follow that edit. The warning appears, and fake coins are added to the level.
