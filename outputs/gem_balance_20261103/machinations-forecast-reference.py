"""Read-only economy reference for the Machinations EV module; no Unity writes."""
import json
import re
from pathlib import Path

ROOT = Path(__file__).parent
raw = json.loads((ROOT / 'unity-economy-snapshot.json').read_text(encoding='utf-8'))
data = {'level': []}
for line in raw['data']['executionLogs'].splitlines():
    match = re.search(r'SNAPSHOT\|([^|]+)\|(.*)', line)
    if not match:
        continue
    try:
        record = json.loads(match[2])
    except ValueError:
        continue
    if not isinstance(record, dict):
        continue
    record = record.get('MonoBehaviour', record)
    if match[1] == 'level':
        data['level'].append(record)
    else:
        data[match[1]] = record
levels = sorted(data['level'], key=lambda item: item['levelNumber'])
assert len(levels) == 120
roadmap = json.loads((ROOT / 'roadmap.json').read_text(encoding='utf-8'))
tags = ['Normal', 'Hard', 'SuperHard', 'Bonus']


def run(proposed):
    spin = [15.8, .17, .13, .09] if proposed else [8150 / 155, 15 / 155, 12 / 155, 10 / 155]
    task = [13.5, .17, .17, .16] if proposed else [360 / 7, 1 / 7, 1 / 7, 0]
    gift = [15, .17, .17, .16] if proposed else [30, 0, 0, 0]
    bronze = [18, .4, 0, 0] if proposed else [25, .5, 0, 0]
    repeat = 2 * spin[0] + 4 * task[0] + (20 if proposed else 200) + gift[0] + bronze[0] - (65 if proposed else 0)
    supply = [2 * spin[t + 1] + 4 * task[t + 1] + gift[t + 1] + bronze[t + 1] for t in range(3)]
    inventory = [0., 0., 0.]
    uses = [3.3, 2.2, 1.4]
    unlocks = [5, 10, 15]
    prices = [100, 120, 150] if proposed else [100, 110, 125]
    balance = 200.
    rows = []
    cumulative_counts = [0, 0, 0, 0]
    cumulative_rewards = 0
    cumulative_fish = [0, 0]
    for day in range(1, 31):
        first, last = (day - 1) * 8 + 1, day * 8
        reward = 0
        for level_number in range(first, last + 1):
            template = level_number if level_number <= 120 else 31 + (level_number - 1) % 20
            tag = roadmap[template - 1][2]
            cumulative_counts[tags.index(tag)] += 1
            reward += dict(zip(tags, [18, 28, 55, 33]))[tag] if proposed else levels[template - 1]['rewardGems']
        cumulative_rewards += reward
        fish_counts = [sum(first <= fish['unlockLevel'] <= last for fish in data['fish']['fishList'][start:end]) for start, end in [(0, 7), (7, 28)]]
        cumulative_fish = [a + b for a, b in zip(cumulative_fish, fish_counts)]
        fish_cost = .7 * sum(a * b for a, b in zip(fish_counts, [40, 70] if proposed else [20, 45]))
        buying = []
        hud = []
        for t in range(3):
            daily_use = uses[t] if last + 1 >= unlocks[t] else 0
            unlock_gift = 3 if (day == 1 and last + 1 >= unlocks[t]) or (day > 1 and first < unlocks[t] <= last + 1) else 0
            before_ad = supply[t] + unlock_gift
            ad = min(.3, max(0, daily_use - inventory[t] - before_ad))
            purchase = max(0, daily_use - inventory[t] - before_ad - ad)
            inventory[t] = max(0, inventory[t] + before_ad + ad + purchase - daily_use)
            buying.append(purchase)
            hud.append(ad)
        booster_cost = sum(amount * price for amount, price in zip(buying, prices))
        balance += reward + repeat - fish_cost - booster_cost
        rows.append(dict(day=day, first=first, last=last, wins=reward, repeat=repeat, fish=fish_cost, boosters=booster_cost, balance=balance, inventory=list(inventory), buys=buying, hud=hud, cumulativeTypeCounts=list(cumulative_counts), cumulativeLevelRewards=cumulative_rewards, cumulativeFishCounts=list(cumulative_fish)))
    return dict(repeat=repeat, boosterSupply=supply, days=rows)


result = {'baseline': run(False), 'proposal': run(True)}
for mode, series in result.items():
    prices = [100, 120, 150] if mode == 'proposal' else [100, 110, 125]
    for row in series['days']:
        total_cost = 0
        for t, (use, unlock) in enumerate(zip([3.3, 2.2, 1.4], [5, 10, 15])):
            r = series['boosterSupply'][t]
            start_day = max(1, -(-(unlock - 1) // 8))
            n = max(0, row['day'] - start_day + 1)
            stock = (start_day - 1) * r + 3
            q = use - r
            if q <= 0:
                bought = 0
            else:
                covered = int(stock // q)
                first_deficit = q * (covered + 1) - stock
                bought = 0 if n <= covered else max(0, first_deficit - .3) + max(0, n - covered - 1) * max(0, q - .3)
            total_cost += bought * prices[t]
        accumulated = sum(d['boosters'] for d in series['days'][:row['day']])
        assert abs(total_cost - accumulated) < 1e-7, (mode, row['day'], total_cost, accumulated)
        row['closedFormCumulativeBoosterCost'] = total_cost
assert abs(result['proposal']['days'][-1]['balance'] - 1014) < 1e-7
assert abs(result['baseline']['days'][-1]['balance'] - 10612.751152073732) < 1e-7
(ROOT / 'machinations-forecast-reference.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
prefix = {}
for mode in ['baseline', 'proposal']:
    counts = [[0] for _ in range(4)]
    for i, level in enumerate(levels):
        tag = roadmap[i][2] if mode == 'proposal' else {15: 'Normal', 25: 'Hard', 50: 'SuperHard', 30: 'Bonus'}[level['rewardGems']]
        for t in range(4):
            counts[t].append(counts[t][-1] + int(tags[t] == tag))
    prefix[mode] = counts
native = dict(prefixCounts=prefix, tagOrder=tags, day30Targets={mode: series['days'][-1]['balance'] for mode, series in result.items()}, fishUnlocks=[[f['unlockLevel'] for f in data['fish']['fishList'][a:b]] for a,b in [(0,7),(7,28)]])
(ROOT / 'machinations-forecast-native-spec.json').write_text(json.dumps(native, separators=(',', ':')), encoding='utf-8')
print(json.dumps({key: {'day1': value['days'][0]['balance'], 'day30': value['days'][-1]['balance'], 'repeat': value['repeat'], 'boosterSupply': value['boosterSupply']} for key, value in result.items()}))
