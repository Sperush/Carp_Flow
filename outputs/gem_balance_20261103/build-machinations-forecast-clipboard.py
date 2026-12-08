"""Create the independent 30-day Register module from the editor's copied schema."""
from pathlib import Path
import base64
import json
import re
import time
from copy import deepcopy
from xml.etree import ElementTree as ET

ROOT = Path(__file__).parent
sample = (ROOT/'machinations-register-connected-sample.xml').read_text(encoding='utf-8')
sample_nodes = ET.fromstring(re.search(r'<nodes\b.*?</nodes>', sample, re.S)[0])
original = (ROOT/'machinations-native-clipboard.xml').read_text(encoding='utf-8')
old = ET.fromstring('<clip>'+original+'</clip>')
seed = {e.tag: e for e in old.find('nodes')}
seed.update({e.tag: e for e in sample_nodes})
spec = json.loads((ROOT/'CarpFlow_Machinations_forecast_formulas.json').read_text(encoding='utf-8'))
nodes = ET.Element('nodes', timestamp=str(int(time.time()*1000)))


def create(tag, label, x=None, y=None, **attrs):
    e = deepcopy(seed[tag])
    e.attrib.pop('description', None)
    e.attrib.update(value=label, descriptionByAi='0', id=str(30000+len(nodes)), index='2', **{k:str(v) for k,v in attrs.items()})
    g = e.find('mxGeometry')
    for child in list(g):
        g.remove(child)
    for child in list(e):
        if child is not g:
            e.remove(child)
    if x is not None:
        g.attrib.update(x=str(x), y=str(y))
    nodes.append(e)
    return e


def reg(label, formula, x, y, chart=None):
    r = create('mxMachinationRegisterCell', label, x, y, formula=formula, updateInEachStep=1)
    if chart:
        ET.SubElement(r, 'chartprop', dict(chartType='0', visible='1', color=chart, useLeftScale='1', legendOrder='0'))
    return r.get('id')


def var(src, dst, letter):
    create('mxStateConnectionCell', '', source=src, target=dst, formulaValue=letter)


def title(html, x, y, width, height=110):
    e = create('mxTextCell', html, x, y)
    e[0].attrib.update(width=str(width),height=str(height))


title('<p><strong>SO SÁNH 30 NGÀY • CARPFLOW V2</strong></p>'
      '<p>Play → bấm +1 ngày hoặc +30 ngày. Cụm này tính theo kỳ vọng và có ví riêng cho hai cấu hình.</p>'
      '<p>Ở mốc mặc định 8 màn thắng/ngày, kiểm tra ngày 30: hiện tại 10.612,75, đề xuất 1.014 gem. Đổi công thức các ô tham số để thử hành vi khác.</p>',
      100, 100, 1500)
day_pool = create('mxPoolShapeCell', 'EV ngày', 420, 285, resource='Ticket', number=0).get('id')
for i, amount in enumerate([1,30]):
    sid = create('mxSourceShapeCell', f'EV +{amount} ngày', 155, 255+95*i, resource='Ticket', activation='interactive').get('id')
    create('mxResourceConnectionCell', '', source=sid,target=day_pool,formulaType='number',formulaValue=amount,allowDecimals=0)

controls = {
    'winsPerDay':'Màn thắng mỗi ngày', 'fishShare':'Tỷ lệ chúc phúc cá',
    'StormUse':'Storm dùng mỗi ngày','RainbowUse':'Rainbow dùng mỗi ngày','VortexUse':'Vortex dùng mỗi ngày',
    'adSpin':'Spin ads muốn dùng','paidSpin':'Spin trả phí muốn dùng','silver':'Số Silver mỗi ngày',
    'passActive':'Bật pass 0 hoặc 1','iap500':'Số gói 500 gem mỗi ngày',
    'extraGemNetPerDay':'Gem ròng tính năng mới mỗi ngày'
}
knobs = {}
for i,(key,label) in enumerate(controls.items()):
    knobs[key] = reg(label, spec['sharedParameters'][key], 790+230*(i%5), 260+100*(i//5))

for mode_i, (mode, model) in enumerate(spec['models'].items()):
    y0 = 560+mode_i*1510
    mode_label = 'HIỆN TẠI' if mode=='baseline' else 'ĐỀ XUẤT'
    title('<p><strong>'+mode_label+'</strong></p><p>Gem ngày = gem đầu + thưởng màn + thu lặp + pass − chi chúc phúc − mua booster thiếu.</p>',
          100, y0, 1080, 77)
    inputs = {'EV ngày': day_pool}
    depth = {'EV ngày':0}
    counts = {}
    constants = {**spec['sharedParameters'], **model['parameters']}
    for item in model['registers']:
        formula = item['formula']
        edges = [inputs[name] for name in item['inputs']]
        selected_knobs = {}
        def replace(m):
            key = m[0]
            if key in knobs:
                if key not in selected_knobs:
                    selected_knobs[key] = chr(97+len(edges))
                    edges.append(knobs[key])
                return selected_knobs[key]
            return str(constants[key]) if key in constants else key
        formula = re.sub(r'\b[A-Za-z][A-Za-z0-9]*\b', replace, formula)
        label = item['label']
        layer = 1+max((depth[name] for name in item['inputs']),default=-1)
        x = 145 + layer*335
        y = y0+130+counts.get(layer,0)*112
        counts[layer] = counts.get(layer,0)+1
        chart = '#85ADF2' if mode=='baseline' else '#67CB9E'
        visible = label=='Ví gem cuối ngày' or label.endswith('tồn cuối ngày')
        node_label = label+(' · '+mode_label if visible else '')
        key = reg(node_label, formula, x, y, chart if visible else None)
        inputs[label] = key
        depth[label] = layer
        for i,src in enumerate(edges):
            var(src,key,chr(97+i))

interaction = (ROOT/'CarpFlow_Machinations_v2.clipboard.txt').read_text(encoding='ascii')
interaction_root = ET.fromstring('<clip>'+base64.b64decode(interaction).decode()+'</clip>')
resources = [group for group in interaction_root.findall('resources') if group[0].get('name') in {'Gem','Ticket'}]
xml = ET.tostring(nodes, encoding='utf-8', short_empty_elements=False) + b''.join(
    ET.tostring(group, encoding='utf-8', short_empty_elements=False) for group in resources
)
payload = base64.b64encode(xml).decode('ascii')
(ROOT/'CarpFlow_Machinations_forecast.clipboard.txt').write_text(payload, encoding='ascii')
print(f'{len(nodes)} forecast components, {len(payload)} characters')
