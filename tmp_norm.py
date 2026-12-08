import sys,collections
path = r"c:\Users\Admin\AppData\LocalLow\Sperush\SnakeLoop\AutoSolverDeadEnds.txt"

def normalize(raw):
    if not raw: return raw
    qLabel = raw.find("Q:")
    if qLabel < 0: return raw
    sLabel = raw.find("|S:", qLabel)
    if sLabel < 0: return raw
    hLabel = raw.find("|H:", sLabel)
    if hLabel < 0: return raw
    prefix = raw[:qLabel]
    qSection = raw[qLabel+2:sLabel]
    qParts = [p.strip() for p in qSection.split(',') if p.strip()]
    qInts = []
    for p in qParts:
        try:
            qInts.append(int(p))
        except:
            pass
    qInts.sort()
    qNorm = ",".join(str(x) for x in qInts)
    if qInts:
        qNorm += ","

    rawS = raw[sLabel+3:hLabel]
    sb = []
    pos = 0
    while pos < len(rawS):
        open_idx = rawS.find('[', pos)
        if open_idx == -1:
            sb.append(rawS[pos:])
            break
        sb.append(rawS[pos:open_idx])
        close_idx = rawS.find(']', open_idx+1)
        if close_idx == -1:
            sb.append(rawS[open_idx:])
            break
        inside = rawS[open_idx+1:close_idx]
        insideParts = [p.strip() for p in inside.split(',') if p.strip()]
        ints = []
        for ip in insideParts:
            try:
                ints.append(int(ip))
            except:
                pass
        ints.sort()
        insideNorm = ",".join(str(x) for x in ints)
        if ints:
            insideNorm += ","
        sb.append('[' + insideNorm + ']')
        pos = close_idx + 1
    sbS = ''.join(sb)
    rest = raw[hLabel:]
    return prefix + 'Q:' + qNorm + '|S:' + sbS + rest

lines = []
with open(path, 'r', encoding='utf-8') as f:
    for ln in f:
        ln2 = ln.rstrip('\n')
        if ln2.strip(): lines.append(ln2)

norm_map = collections.defaultdict(list)
for raw in lines:
    try:
        norm = normalize(raw)
    except Exception as e:
        norm = raw
    norm_map[norm].append(raw)

groups = sorted(norm_map.items(), key=lambda kv: len(kv[1]), reverse=True)

print(f'Total raw lines: {len(lines)}')
print(f'Unique normalized patterns: {len(groups)}')
print('')
for idx,(norm, raws) in enumerate(groups, start=1):
    count = len(raws)
    raw_example = raws[0]
    qLabel = raw_example.find('Q:')
    sLabel = raw_example.find('|S:', qLabel)
    first_q = ''
    if qLabel>=0 and sLabel>=0:
        qSection = raw_example[qLabel+2:sLabel]
        qParts = [p.strip() for p in qSection.split(',') if p.strip()]
        if qParts: first_q = qParts[0]
    # capacity
    cap = ''
    try:
        cap = norm.split('|',1)[0]
    except:
        cap = ''
    # shorten norm
    short = norm if len(norm)<=240 else (norm[:200] + '...' + norm[-36:])
    print(f'{idx:2d}. Count={count:2d} | Cap={cap:6s} | Q.first={first_q:4s} | {short}')
