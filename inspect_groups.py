import json
import os

curves = [0, 1, 1, 2, 2, 3, 3, 3, 1, 2, 4, 5]
base_dir = r"d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Datas\100_level_old\100_level"

for i in range(1, 13):
    path = os.path.join(base_dir, f"{i}.json")
    if os.path.exists(path):
        with open(path, 'r', encoding='utf-8') as f:
            data = json.load(f)
        holes = data.get('blackHoles', [])
        if holes and len(holes) > 0:
            groups = holes[0].get('group', [])
            print(f"lvl {i} : {len(groups)} groups, diff {curves[i-1]}")
