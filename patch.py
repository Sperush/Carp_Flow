import os

path = r'd:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Scripts\Runtime\GameplaySystem\GameplayElements\Arrow.cs'
with open(path, 'r', encoding='utf-8') as f:
    text = f.read()

target = r'while (_pathDistances[0] < _headPathDistance - _pathDistances.Count)'
replacement = r'while (_pathDistances.Count > 0 && _pathDistances[0] < _headPathDistance - _positions.Count)'

if target in text:
    text = text.replace(target, replacement)
    with open(path, 'w', encoding='utf-8') as f:
        f.write(text)
    print("Success")
else:
    print("Target not found. Looking for lines containing '_headPathDistance - _pathDistances.Count':")
    for i, line in enumerate(text.splitlines()):
        if '_pathDistances.Count' in line:
            print(f"[{i+1}] {repr(line)}")
