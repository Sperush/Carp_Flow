import re,sys,collections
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
try:
    with open(path, 'r', encoding='utf-8') as f:
        lines = [ln.rstrip('\n') for ln in f if ln.strip()]
except Exception as e:
    print('ERROR: cannot read file:', e)
    sys.exit(1)

norm_map = collections.defaultdict(list)
for raw in lines:
    try:
        norm = normalize(raw)
    except Exception as e:
        norm = raw
    norm_map[norm].append(raw)

# sort by frequency
groups = sorted(norm_map.items(), key=lambda kv: len(kv[1]), reverse=True)

out_lines = []
out_lines.append(f'Total raw lines: {len(lines)}')
out_lines.append(f'Unique normalized patterns: {len(groups)}')
out_lines.append('Top patterns:')
max_show = min(20, len(groups))
for i in range(max_show):
    norm, raws = groups[i]
    count = len(raws)
    # extract example Q:first from one raw
    raw_example = raws[0]
    qLabel = raw_example.find('Q:')
    sLabel = raw_example.find('|S:', qLabel)
    qSection = ''
    first_q = ''
    if qLabel >=0 and sLabel >= 0:
        qSection = raw_example[qLabel+2:sLabel]
        qParts = [p.strip() for p in qSection.split(',') if p.strip()]
        if qParts:
            first_q = qParts[0]
    # shorten normalized key for display
    short_norm = norm
    if len(short_norm) > 220:
        short_norm = short_norm[:200] + '...' + short_norm[-18:]
    out_lines.append(f'{i+1}. Count={count} | Example Q.first={first_q} | Norm={short_norm}')

print('\n'.join(out_lines))
