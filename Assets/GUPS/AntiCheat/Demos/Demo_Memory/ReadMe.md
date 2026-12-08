# Demo - Protected Memory

A score is just a number sitting in memory. A memory editor, such as Cheat Engine, can search for that number and change it. This demo shows the difference between a normal score and a protected one.

## What you play

It is a small space shooter. Move with A and D, or the arrow keys. Shoot asteroids for 10 points. Getting hit costs 10 points.

When the scene starts, a dialog asks you to play **Without Anti-Cheat** or **With Anti-Cheat**. That choice decides how the score is stored. The game itself never changes the score except for those hits and shots. To cheat, you use a memory editor from outside the game.

**Pause** freezes the game so you can search memory while nothing else is moving. **Continue** starts the game again and updates the score label.

## The two choices

- **Without Anti-Cheat.** The score is a normal number. If you find it in a memory editor and change it, that new number is the score. Continue shows it. Nothing warns you, because this path has no protection.
- **With Anti-Cheat.** The score is a protected number (`ProtectedInt32`). The game does not keep the real score as the plain number a scanner usually finds. The same kind of edit does not change the score you play with. If the protected value was tampered with, a message appears on screen.

## Try it

1. Press play and choose **Without Anti-Cheat**. Shoot an asteroid so the score is 10. Press **Pause**, change that 10 with a memory editor, then press **Continue**. The label shows the number you typed.
2. Play again and choose **With Anti-Cheat**. Shoot an asteroid, pause, and try the same edit. Press **Continue**. The score does not follow that edit. If the protected value was changed, the warning message shows up.
