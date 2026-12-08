"""Build a clipboard graph from cells copied out of the CarpFlow editor."""
from pathlib import Path
from xml.etree import ElementTree as ET
from copy import deepcopy
from html import escape
import base64
import time

ROOT = Path(__file__).parent
original = ET.fromstring('<clipboard>' + (ROOT / 'machinations-native-clipboard.xml').read_text(encoding='utf-8') + '</clipboard>')
templates = {e.get('id'): e for e in original.find('nodes')}
resources = {e[0].get('name'): e for e in original.findall('resources')}
nodes = ET.Element('nodes', timestamp=str(int(time.time() * 1000)))
positions = {}


def cell(template, name, x=None, y=None, **attrs):
    element = deepcopy(templates[str(template)])
    key = str(10001 + len(nodes))
    element.attrib.update(id=key, value=name, descriptionByAi='0')
    element.attrib.pop('description', None)
    element.attrib.update({k: str(v) for k, v in attrs.items()})
    geometry = element.find('mxGeometry')
    for child in list(geometry):
        geometry.remove(child)
    if x is not None:
        geometry.attrib.update(x=str(x), y=str(y))
        positions[key] = x, y
    for child in list(element):
        if child.tag != 'mxGeometry':
            element.remove(child)
    nodes.append(element)
    return key


def pool(name, x, y, resource='Ticket', initial=0, capacity=None, chart=None):
    attrs = dict(resource=resource, number=initial)
    if capacity is not None:
        attrs.update(capacity=capacity, displayCapacity=1)
    key = cell(211, name, x, y, **attrs)
    if chart:
        ET.SubElement(nodes[-1], 'chartprop', dict(chartType='0', visible='1', color=chart, useLeftScale='1'))
    return key


def source(name, x, y, resource, mode='interactive'):
    return cell(203, name, x, y, resource=resource, activation=mode)


def convert(name, x, y, resource='Ticket', mode='interactive'):
    return cell(215, name, x, y, resource=resource, activation=mode)


def drain(name, x, y, mode='interactive'):
    return cell(212, name, x, y, activation=mode)


def edge(src, dst, amount=1, name='', kind='number', points=()):
    style = templates['225'].get('style')
    if not points:
        style = style.replace('orthogonalEdgeStyle', 'straight')
    key = cell(225, name, source=src, target=dst, formulaType=kind, formulaValue=amount, style=style)
    if points:
        array = ET.SubElement(nodes[-1][0], 'Array', {'as': 'points'})
        for i, (x, y) in enumerate(points):
            ET.SubElement(array, 'point', {'x': str(x), 'y': str(y), 'as': str(i)})
    return key


def trigger(src, dst, name=''):
    return cell(233, name, source=src, target=dst)


def note(title, body, x, y, width=900, height=138):
    html = '<p><strong>' + escape(title) + '</strong></p>' + ''.join('<p>' + escape(line) + '</p>' for line in body)
    cell(205, html, x, y)
    nodes[-1][0].attrib.update(width=str(width), height=str(height))


def action_reward(action, resource, amount, dest, x, y, name):
    reward = source(name, x, y, resource, 'passive')
    trigger(action, reward)
    edge(reward, dest, amount)


def quota(name, amount, x, y):
    q = pool(name, x, y, initial=amount, capacity=amount)
    edge(new_day, q, amount, '', points=((x+23, 440),))
    return q


def exchange(name, x, y, inputs, resource, outputs, mode='interactive'):
    obj = convert(name, x, y, resource, mode)
    for src, amount in inputs:
        edge(src, obj, amount)
    for dst, amount in outputs:
        edge(obj, dst, amount)
    return obj


def random_pool(name, rows, x, y):
    gate = cell(216, name, x + 470, y + 75)
    assert sum(row[2] for row in rows) == 100
    for i, (kind, amount, chance) in enumerate(rows):
        yy = y + i*113
        result = pool(f'Kết quả {i+1}', x + 690, yy)
        edge(gate, result, chance, f'{amount} {kind}', 'chance')
        pay = convert(f'{amount} {kind}', x + 860, yy, kind, 'passive')
        edge(result, pay)
        trigger(result, pay)
        edge(pay, inventory[kind], amount)
    return gate


def roll(name, gate, x, y, inputs):
    c = exchange(name, x, y, inputs, 'Ticket', [(gate, 1)])
    trigger(c, gate)
    return c


def blessing(label, y, count, cost, reward):
    eligible = pool(f'Cá {label} đủ điều kiện', 3150, y+125, 'Ca', count)
    done = pool(f'Cá {label} hoàn tất', 4080, y+125, 'Ca', chart='#DCAF5D')
    gate = cell(216, f'{label} 50/50', 3820, y)
    action = exchange(f'Chúc phúc {label}', 3520, y, [(wallet, cost), (eligible, 1)], 'Ca', [(gate, 1)])
    trigger(action, gate)
    edge(gate, eligible, 50, 'Thất bại', 'chance', ((3700,y+200),))
    edge(gate, done, 50, 'Thành công', 'chance')
    action_reward(done, 'Gem', reward, wallet, 4270, y+125, f'Thưởng {reward} gem')
    return eligible


note('CARPFLOW • ĐỀ XUẤT V2', [
    'Play rồi chọn hành động có biểu tượng bàn tay. Ví v2 có 200 gem, các luồng v2 đi vào ví này.',
    'Bấm Sang ngày để cấp lại hạn mức. IAP và kích hoạt pass là thao tác mô phỏng.',
    'Bản tương tác dùng xác suất từng lượt. Đối chiếu số trung bình 30 ngày trong sheet kinh tế v2.'
], 2950, 100, 1450)
wallet = pool('Ví gem v2', 4330, 540, 'Gem', 200, chart='#72A2EC')
level = pool('Màn hiện tại', 3440, 540, initial=1)
day = pool('Ngày', 3080, 330, initial=1)
new_day = source('Sang ngày', 2960, 330, 'Ticket')
edge(new_day, day)

note('TIẾN TRÌNH VÀ NẠP GEM', [
    'Chọn đúng loại màn theo tiến trình đang thử. Các nhánh IAP tương ứng với 5 gói gem.'
], 2950, 500, 440, 88)
win_counts = []
for i, (kind, amount) in enumerate(zip(['Normal', 'Hard', 'Boss', 'Bonus'], [18, 28, 55, 33])):
    y = 670 + 105*i
    s = source(f'Thắng {kind}', 3000, y, 'Ticket')
    event = pool(f'Đã thắng {kind}', 3210, y)
    edge(s, event)
    action_reward(event, 'Gem', amount, wallet, 3820, y, f'Thưởng {amount} gem')
    count = source('Tiến 1 màn', 3440, y, 'Ticket', 'passive')
    trigger(event, count)
    edge(count, level)
    win_counts.append(count)
for i, amount in enumerate([500, 1200, 3200, 7000, 16000]):
    s = source(f'IAP {amount:,} gem', 4620, 570+100*i, 'Gem')
    edge(s, wallet, amount)

inventory = {'Gem': wallet}
for i, (name, cost, unlock, color) in enumerate(zip(['Storm','Rainbow','Vortex'], [100,120,150], [5,10,15], ['#77A5F3','#E99ACD','#8CD2AD'])):
    y = 1250 + 170*i
    inv = inventory[name] = pool('Kho '+name, 4250, y, name, chart=color)
    exchange('Mua '+name, 3950, y, [(wallet,cost)], name, [(inv,1)])
    edge(inv, drain('Dùng '+name, 4490, y))
    permit = pool(f'Quà {name} · 1 lần', 3020, y, initial=1)
    progress = pool(f'Mốc {unlock} · {name}', 3250, y, initial=1)
    for win_count in win_counts:
        edge(win_count, progress)
    exchange(f'Nhận 3 {name}', 3580, y, [(permit,1),(progress,unlock)], name, [(inv,3)])
inventory['RareFish'] = pool('Cá cầu vồng hiếm', 4650, 1630, 'RareFish', chart='#DFC46B')

hud = quota('Ads HUD · tổng 1/ngày', 1, 3100, 1830)
for i, kind in enumerate(['Storm','Rainbow','Vortex']):
    exchange(f'Ads lấy {kind}', 3450+240*i, 1830, [(hud,1)], kind, [(inventory[kind],1)])
note('BOOSTER VÀ QUẢNG CÁO', [
    'Nhận quà mốc 5/10/15 mỗi loại một lần. Ba lựa chọn ads dùng chung một lượt/ngày.',
    'Thử ads HUD khi đã mở loại booster và kho đang thiếu. Điều kiện kho trống và đã mở do người thử kiểm soát.'
], 2950, 1940, 1140)

continue_pool = pool('Lượt hồi sinh v2', 4250, 2200, 'Continue')
edge(continue_pool, drain('Dùng hồi sinh', 4510, 2200))
ads_revive = source('Hồi sinh bằng ads', 3680, 2100, 'Continue')
edge(ads_revive, continue_pool)
rev1 = pool('Quyền hồi sinh 1', 3100, 2220, initial=1, capacity=1)
rev2 = pool('Quyền hồi sinh 2', 3100, 2340, capacity=1)
first = exchange('Hồi sinh 1', 3690, 2220, [(wallet,100),(rev1,1)], 'Continue', [(continue_pool,1)])
action_reward(first, 'Ticket', 1, rev2, 3430, 2340, 'Mở lần 2')
exchange('Hồi sinh 2', 3690, 2340, [(wallet,150),(rev2,1)], 'Continue', [(continue_pool,1)])
attempt = pool('Màn mới · sự kiện', 3110, 2490, capacity=1)
edge(source('Bắt đầu lượt màn mới', 2940, 2490, 'Ticket'), attempt)
reset_rev2 = drain('Xóa quyền lần 2', 3440, 2490, 'passive')
edge(rev2, reset_rev2)
trigger(attempt, reset_rev2)
action_reward(attempt, 'Ticket', 1, rev1, 3300, 2570, 'Cấp lại quyền lần 1')
cleanup_attempt = drain('Xử lý sự kiện', 3100, 2590, 'automatic')
edge(attempt, cleanup_attempt)

blessing('Mono', 2850, 7, 30, 20)
blessing('Bi', 3200, 21, 50, 30)
note('CHÚC PHÚC', [
    'Nạp sẵn 7 Mono và 21 Bi để thử vòng chúc phúc. Bản kỳ vọng dùng mốc mở từng cá từ Unity.',
    'Mono tốn 30 gem/lượt, thành công nhận 20. Bi tốn 50, thành công nhận 30. Thất bại giữ cá để thử lại.'
], 2950, 3470, 1120)

spin = random_pool('Lucky Spin · 8 ô', [
    ('Gem',10,30),('Storm',1,17),('Gem',30,20),('Rainbow',1,13),
    ('Gem',60,8),('Vortex',1,9),('Gem',100,2),('RareFish',1,1)
], 5050, 660)
for i, (label, maximum, cost) in enumerate([('Miễn phí',1,0),('Xem ads',1,0),('Trả 80 gem',3,80)]):
    y = 660+110*i
    q = quota('Spin · '+label, maximum, 4950, y)
    roll('Quay · '+label, spin, 5230, y, [(q,1)] + ([(wallet,cost)] if cost else []))

task = random_pool('Quà từng task', [
    ('Gem',20,25),('Gem',30,20),('Gem',50,5),('Storm',1,17),('Rainbow',1,17),('Vortex',1,16)
], 5050, 1660)
task_quota = quota('Task còn lại', 4, 4950, 1690)
task_action = roll('Claim 1 task', task, 5230, 1690, [(task_quota,1)])
task_done = pool('Task đã claim', 5170, 1900, capacity=4)
action_reward(task_action, 'Ticket', 1, task_done, 5060, 1810, 'Ghi 1 task')
exchange('Đủ 4 task · +20 gem', 5170, 2025, [(task_done,4)], 'Gem', [(wallet,20)])
day_event = pool('Sự kiện đầu ngày', 3290, 330, capacity=1)
edge(new_day, day_event)
cleanup_day = drain('Xử lý đầu ngày', 3500, 330, 'automatic')
edge(day_event, cleanup_day)
for i in range(4):
    d = drain('Xóa tiến độ task', 4900 + 95*i, 2155, 'passive')
    edge(task_done, d)
    trigger(day_event, d)

gift = random_pool('Daily Gift', [('Gem',30,50),('Storm',1,17),('Rainbow',1,17),('Vortex',1,16)], 5050, 2470)
roll('Mở quà ngày', gift, 5230, 2470, [(quota('Quà ngày · 1',1,4950,2470),1)])
bronze = random_pool('Bronze Chest', [('Gem',30,60),('Storm',1,40)], 5050, 3050)
roll('Mở Bronze bằng ads', bronze, 5230, 3050, [(quota('Bronze ads · 1',1,4950,3050),1)])
silver = random_pool('Silver Chest', [('Storm',1,30),('Rainbow',1,25),('Vortex',1,15),('Gem',20,30)], 5050, 3420)
roll('Mở Silver · 120 gem', silver, 5230, 3420, [(wallet,120)])

pass_left = pool('Pass · ngày còn lại', 3290, 3880, capacity=30)
activate_pass = source('Kích hoạt pass 30 ngày', 2950, 3880, 'Ticket')
edge(activate_pass, pass_left, 30)
expire = drain('Qua ngày · giảm hạn', 3550, 3790, 'passive')
edge(pass_left, expire)
trigger(day_event, expire)
pass_quota = quota('Pass · nhận 1/ngày', 1, 3290, 4020)
pass_claim = exchange('Nhận pass · +100 gem', 3790, 3990, [(pass_left,1),(pass_quota,1)], 'Gem', [(wallet,100)])
action_reward(pass_claim, 'Ticket', 1, pass_left, 3530, 3990, 'Giữ hạn còn lại')
noads = pool('Quyền No Ads', 3320, 4210, capacity=1)
edge(source('Mua No Ads mô phỏng', 2950, 4210, 'Ticket'), noads)
note('PHẦN THƯỞNG VÀ QUY TẮC', [
    'Mỗi lượt spin, task, gift, Bronze hoặc Silver nhận một kết quả. Cá hiếm được đếm riêng, chưa áp quy tắc cá trùng.',
    'Quyền No Ads được theo dõi riêng. Ads nhận thưởng vẫn là lựa chọn độc lập.',
    'Nút thắng màn và nút bắt đầu lượt màn là sự kiện thử do người dùng kích hoạt.'
], 4900, 4010, 1180, 150)

for name, color, basis in [
    ('Ticket','#A5AEC1','Continue'), ('Rainbow','#CF7BCB','Storm'),
    ('Vortex','#6ABF9C','Storm'), ('RareFish','#D6AF55','Ca')
]:
    g = deepcopy(resources[basis])
    icon = g[0].get('icon').replace(g[0].get('color'), color)
    g[0].attrib.update(name=name, displayName=name, color=color, icon=icon, default='0')
    resources[name] = g

all_ids = {e.get('id') for e in nodes}
for connection in nodes:
    if connection.tag.endswith('ConnectionCell'):
        assert connection.get('source') in all_ids and connection.get('target') in all_ids

xml = ET.tostring(nodes, encoding='utf-8', short_empty_elements=False) + b''.join(
    ET.tostring(group, encoding='utf-8', short_empty_elements=False) for group in resources.values()
)
(ROOT / 'CarpFlow_Machinations_v2.clipboard.txt').write_text(base64.b64encode(xml).decode('ascii'), encoding='ascii')
print(f'{len(nodes)} components, {len(positions)} nodes')
