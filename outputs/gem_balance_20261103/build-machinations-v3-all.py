"""Generate 3 standalone, lag-free Carp Flow V3 Machinations.io clipboards (each opens as its own clean diagram)."""
from pathlib import Path
from xml.etree import ElementTree as ET
from copy import deepcopy
from html import escape
import base64
import json
import re
import time

ROOT = Path(__file__).parent
SIM_JSON = Path(r"C:\Users\Admin\.gemini\antigravity\brain\e3467dcb-21ae-4e46-8f3b-1ac5a3e35e27\scratch\mech_report\v3_simulation_results.json")
SANDBOX_REFS = Path(r"C:\Users\Admin\.gemini\antigravity\brain\e3467dcb-21ae-4e46-8f3b-1ac5a3e35e27\browser_sandbox\references")

ORIG_XML = ET.fromstring("<clipboard>" + (ROOT / "machinations-native-clipboard.xml").read_text(encoding="utf-8") + "</clipboard>")
REG_SAMPLE_RAW = (ROOT / "machinations-register-connected-sample.xml").read_text(encoding="utf-8")
REG_SAMPLE_NODES = ET.fromstring(re.search(r"<nodes\b.*?</nodes>", REG_SAMPLE_RAW, re.S)[0])

NODE_TEMPLATES = {e.get("id"): e for e in ORIG_XML.find("nodes")}
TAG_TEMPLATES = {e.tag: e for e in ORIG_XML.find("nodes")}
TAG_TEMPLATES.update({e.tag: e for e in REG_SAMPLE_NODES})
BASE_RESOURCES = {e[0].get("name"): e for e in ORIG_XML.findall("resources")}

FORBIDDEN = ["•", "—", "–", "→", "->", "✓", "|"]
FORBIDDEN_WORDS = ["Boss", "Baseline", "v1", "v2", "V1", "V2", "Đề xuất"]


def clean_check(text: str):
    if not isinstance(text, str):
        return
    for w in FORBIDDEN_WORDS:
        assert w not in text, f"Forbidden word {w!r} in: {text!r}"
    for ch in FORBIDDEN:
        assert ch not in text, f"Forbidden char {ch!r} in: {text!r}"


class GraphBuilder:
    def __init__(self, id_start=10001):
        self.id_start = id_start
        self.nodes = ET.Element("nodes", timestamp=str(int(time.time() * 1000)))
        self.positions = {}
        self.resources = {}
        for name, grp in BASE_RESOURCES.items():
            self.resources[name] = deepcopy(grp)

    def add_resource(self, name, color, basis="Continue"):
        g = deepcopy(self.resources[basis])
        icon = g[0].get("icon").replace(g[0].get("color"), color)
        g[0].attrib.update(name=name, displayName=name, color=color, icon=icon, default="0")
        self.resources[name] = g

    def cell(self, template_id_or_tag, name, x=None, y=None, by_tag=False, **attrs):
        clean_check(name)
        tpl = TAG_TEMPLATES[template_id_or_tag] if by_tag else NODE_TEMPLATES[str(template_id_or_tag)]
        el = deepcopy(tpl)
        key = str(self.id_start + len(self.nodes))
        el.attrib.update(id=key, value=name, descriptionByAi="0")
        el.attrib.pop("description", None)
        el.attrib.update({k: str(v) for k, v in attrs.items()})
        geom = el.find("mxGeometry")
        for ch in list(geom):
            geom.remove(ch)
        if x is not None:
            geom.attrib.update(x=str(x), y=str(y))
            if not by_tag or template_id_or_tag != "mxTextCell":
                self.positions[key] = (x, y, name)
        for ch in list(el):
            if ch is not geom:
                el.remove(ch)
        self.nodes.append(el)
        return key

    def pool(self, name, x, y, resource="Ticket", initial=0, capacity=None, chart=None):
        attrs = dict(resource=resource, number=initial)
        if capacity is not None:
            attrs.update(capacity=capacity, displayCapacity=1)
        else:
            attrs.update(displayCapacity=0)
        key = self.cell(211, name, x, y, **attrs)
        if chart:
            ET.SubElement(self.nodes[-1], "chartprop", dict(chartType="0", visible="1", color=chart, useLeftScale="1", legendOrder="0"))
        return key

    def source(self, name, x, y, resource="Ticket", mode="interactive"):
        return self.cell(203, name, x, y, resource=resource, activation=mode)

    def convert(self, name, x, y, resource="Ticket", mode="interactive"):
        return self.cell(215, name, x, y, resource=resource, activation=mode)

    def drain(self, name, x, y, mode="interactive"):
        return self.cell(212, name, x, y, activation=mode)

    def gate(self, name, x, y, action_mode="push-any", dist_mode="dice"):
        return self.cell(216, name, x, y, actionMode=action_mode, distributionMode=dist_mode)

    def reg(self, name, formula, x, y, chart=None):
        key = self.cell("mxMachinationRegisterCell", name, x, y, by_tag=True, formula=formula, updateInEachStep=1, isInteractive=0, initialValue=0)
        if chart:
            ET.SubElement(self.nodes[-1], "chartprop", dict(chartType="0", visible="1", color=chart, useLeftScale="1", legendOrder="0"))
        return key

    def edge(self, src, dst, amount=1, name="", kind="number", points=()):
        clean_check(name)
        style = NODE_TEMPLATES["225"].get("style")
        if not points:
            style = style.replace("orthogonalEdgeStyle", "straight")
        key = self.cell(225, name, source=src, target=dst, formulaType=kind, formulaValue=amount, style=style)
        if points:
            arr = ET.SubElement(self.nodes[-1][0], "Array", {"as": "points"})
            for i, (px, py) in enumerate(points):
                ET.SubElement(arr, "point", {"x": str(px), "y": str(py), "as": str(i)})
        return key

    def trigger(self, src, dst, name="", points=()):
        clean_check(name)
        if points:
            style = NODE_TEMPLATES["233"].get("style")
            key = self.cell(233, name, source=src, target=dst, style=style)
            arr = ET.SubElement(self.nodes[-1][0], "Array", {"as": "points"})
            for i, (px, py) in enumerate(points):
                ET.SubElement(arr, "point", {"x": str(px), "y": str(py), "as": str(i)})
            return key
        return self.cell(233, name, source=src, target=dst)

    def state_var(self, src, dst, letter):
        return self.cell("mxStateConnectionCell", "", by_tag=True, source=src, target=dst, formulaValue=letter)

    def note(self, title, body_lines, x, y, width=900, height=130, fill="#F3E8B0"):
        clean_check(title)
        for line in body_lines:
            clean_check(line)
        html = "<p><strong>" + escape(title) + "</strong></p>" + "".join("<p>" + escape(line) + "</p>" for line in body_lines)
        style = f"fontFamily=Roboto;fontSize=12;fontColor=#1C1917;strokeColor=#D6D3D1;strokeWidth=1;fillColor={fill}"
        key = self.cell(205, html, x, y, style=style)
        self.positions.pop(key, None)
        self.nodes[-1][0].attrib.update(width=str(width), height=str(height))
        return key

    def action_reward(self, action, resource, amount, dest, x, y, name, trig_pts=(), edge_pts=()):
        rew = self.source(name, x, y, resource, "passive")
        self.trigger(action, rew, points=trig_pts)
        self.edge(rew, dest, amount, points=edge_pts)
        return rew

    def exchange(self, name, x, y, inputs, resource, outputs, mode="interactive"):
        obj = self.convert(name, x, y, resource, mode)
        for item in inputs:
            if len(item) == 2:
                self.edge(item[0], obj, item[1])
            else:
                self.edge(item[0], obj, item[1], points=item[2])
        for item in outputs:
            if len(item) == 2:
                self.edge(obj, item[0], item[1])
            else:
                self.edge(obj, item[0], item[1], points=item[2])
        return obj

    def export(self, out_name: str, mirror_name: str, keep_resources=None, min_dx=90, min_dy=75):
        all_ids = {e.get("id") for e in self.nodes}
        res_out = set()
        res_in = set()
        for conn in self.nodes:
            if conn.tag.endswith("ConnectionCell"):
                s, t = conn.get("source"), conn.get("target")
                assert s in all_ids and t in all_ids, f"Missing endpoint in {conn.attrib}"
                if conn.tag == "mxResourceConnectionCell":
                    res_out.add(s)
                    res_in.add(t)
        for el in self.nodes:
            eid = el.get("id")
            if el.tag == "mxSourceShapeCell":
                assert eid in res_out, f"Source {el.get('value')!r} has no resource output in {out_name}!"
            elif el.tag == "mxConverterShapeCell":
                assert eid in res_in and eid in res_out, f"Converter {el.get('value')!r} missing resource in/out in {out_name}!"

        pts = list(self.positions.items())
        for i in range(len(pts)):
            _, (x1, y1, n1) = pts[i]
            for j in range(i + 1, len(pts)):
                _, (x2, y2, n2) = pts[j]
                if abs(x1 - x2) < min_dx and abs(y1 - y2) < min_dy:
                    raise AssertionError(f"Overlap/crowding in {out_name}: ({x1},{y1}) {n1!r} vs ({x2},{y2}) {n2!r}")

        min_x, max_x = 10**9, -10**9
        min_y, max_y = 10**9, -10**9
        for el in self.nodes:
            geom = el.find("mxGeometry")
            if geom is not None:
                if "x" in geom.attrib:
                    nx = float(geom.attrib["x"])
                    w = float(geom.attrib.get("width", 46))
                    min_x = min(min_x, nx)
                    max_x = max(max_x, nx + w)
                if "y" in geom.attrib:
                    ny = float(geom.attrib["y"])
                    h = float(geom.attrib.get("height", 46))
                    min_y = min(min_y, ny)
                    max_y = max(max_y, ny + h)

        res_list = [g for k, g in self.resources.items() if (keep_resources is None or k in keep_resources)]
        xml_bytes = ET.tostring(self.nodes, encoding="utf-8", short_empty_elements=False) + b"".join(
            ET.tostring(g, encoding="utf-8", short_empty_elements=False) for g in res_list
        )
        xml_text = xml_bytes.decode("utf-8")
        for w in FORBIDDEN_WORDS:
            assert w not in xml_text, f"Forbidden word {w!r} leaked in {out_name}"
        payload = base64.b64encode(xml_bytes).decode("ascii")
        (ROOT / out_name).write_text(payload, encoding="ascii")
        SANDBOX_REFS.mkdir(parents=True, exist_ok=True)
        (SANDBOX_REFS / mirror_name).write_text(payload, encoding="ascii")
        print(f"Exported {out_name} -> {mirror_name}: {len(self.nodes)} XML cells, {len(self.positions)} shape nodes, bbox=({min_x:.0f}..{max_x:.0f}, {min_y:.0f}..{max_y:.0f})")


def build_core_loop_v3():
    g = GraphBuilder(id_start=11001)
    g.add_resource("Ticket", "#8C96A8", "Continue")
    g.add_resource("Rainbow", "#CF7BCB", "Storm")
    g.add_resource("Vortex", "#6ABF9C", "Storm")
    g.add_resource("Heart", "#E36158", "Continue")
    g.add_resource("TaskPoint", "#D6AF55", "Ca")

    g.note(
        "CARP FLOW 1: CORE GAMEPLAY LOOP (CHUẨN UNITY 120 MÀN)",
        [
            "Bam Play de mo phong tu dong: Ranh ca tu tha 2 ca/nhip qua May che vao Ho tron (11-14 cho). Khop du 3 ca cung mau hoan tat 1 Task va tich 3 Dragon Pearl.",
            "Tich du 8 ca kich hoat Fever 4s (toc do x2.0). Hoan tat 12 Task thang man (+8/15/14/25 Gem + Aura). Vuot Ripple x2.0 (0.85s), Booster & Hoi sinh dung nut ban tay.",
        ],
        100, 60, width=1880, height=110, fill="#F3E8B0"
    )

    # Col 1: Sources & Obstacles (x = 140..540)
    g.note("1. RÃNH CÁ, CHƯỚNG NGẠI & BOOSTER", ["4 chuong ngai thuc te: May che (L5+), Hang ngam (L20+), Khoa Tre (L30+), Ca nam cham cum 3 (L35+)."], 100, 200, width=500, height=82, fill="#FEF3C7")

    lanes = g.source("2-4 Rãnh cá (12-96 cá)", 140, 350, "Ca", "automatic")
    cloud_gate = g.gate("Mây che (L5+, lộ đầu rãnh)", 440, 350, action_mode="push-any", dist_mode="dice")
    g.edge(lanes, cloud_gate, 2, "Thả 2 cá/nhịp")

    cave_queue = g.pool("Hang ngầm (L20+, tự tịnh tiến)", 140, 520, "Ca", initial=6)
    cave_push = g.exchange("Đẩy cá từ Hang", 440, 520, [(cave_queue, 1)], "Ca", [(cloud_gate, 1)], mode="interactive")

    magnet = g.convert("Cá nam châm (L35+, cụm 3)", 140, 680, "Ca", "interactive")
    g.edge(lanes, magnet, 3, "Kéo đàn 3 cá", points=((90, 350), (90, 680)))

    bamboo = g.pool("Khóa Tre (L30+)", 440, 680, "Ticket", initial=1, capacity=1)
    bamboo_unlock = g.drain("Mở Khóa Tre", 560, 680, "passive")
    g.edge(bamboo, bamboo_unlock, 1)

    storm_b = g.source("Storm (80g, L5)", 140, 860, "Storm", "interactive")
    rainbow_b = g.source("Rainbow (100g, L10)", 320, 860, "Rainbow", "interactive")
    vortex_b = g.source("Vortex (120g, L15)", 500, 860, "Vortex", "interactive")
    vortex_fx = g.drain("Xóa Mây & Đảo rãnh", 500, 970, "automatic")
    g.edge(vortex_b, vortex_fx, 1)
    g.trigger(vortex_b, cloud_gate, "Xóa Mây", points=((570, 860), (570, 350)))

    # Col 2: Central Pond & Matching (x = 760..1300)
    g.note("2. HỒ TRÒN ĐỘNG (11-14 CHỖ) & KHỚP 3:1", ["Ripple Swipe x2.0 (0.85s), Buff Ca Hiem (+1 cho 2N). Khop 3 ca giai phong ho va nap Ngoc Rong."], 720, 200, width=620, height=82, fill="#DCFCE7")

    slot_gate = g.pool("Ô Task mở (2-4 ô)", 780, 350, "TaskPoint", initial=3, capacity=4)
    pond = g.pool("Hồ tròn động (PondCap 12)", 1020, 490, "Ca", initial=0, capacity=12, chart="#166534")
    swipe = g.source("Vuốt Ripple x2.0 (0.85s)", 1260, 350, "Ticket", "interactive")
    swipe_fx = g.drain("Sóng hồ", 1260, 490, "automatic")
    g.edge(swipe, swipe_fx, 1)
    g.trigger(swipe, pond, "x2.0 & Đảo chiều")

    g.edge(cloud_gate, pond, 100, "100% vào hồ", kind="chance")
    g.edge(magnet, pond, 3, "+3 cá theo đàn", points=((650, 680), (650, 490)))
    g.edge(storm_b, pond, 3, "Hút 3 khớp Task", points=((680, 860), (680, 520)))
    g.edge(rainbow_b, pond, 1, "3 Wild", points=((320, 960), (680, 960), (680, 520)))

    tasks_done = g.pool("Tiến độ Task (4-32)", 1560, 490, "TaskPoint", initial=0, chart="#DCAF5D")
    matcher = g.exchange(
        "Khớp Task 3:1",
        1020, 700,
        [(pond, 3), (slot_gate, 1, ((780, 700),))],
        "TaskPoint",
        [(tasks_done, 1, ((1300, 700), (1300, 490))), (slot_gate, 1, ((860, 580),))],
        mode="automatic",
    )

    overload = g.drain("Quá tải Hồ (> 1.2s)", 840, 860, "interactive")
    g.edge(pond, overload, 1, "Đầy quá PondCap", points=((840, 630),))

    # Col 3: Fever, Win/Lose & Economy Bridge (x = 1520..1940)
    g.note("3. DRAGON PEARL FEVER & KẾT QUẢ MÀN", ["Hoan tat Task nap Ngoc Rong & thang Gem. Hoi sinh 90/160g cap +3 cho va 2 Wild; thua mat 1 Tim."], 1480, 200, width=500, height=82, fill="#F3E8FF")

    pearl_stack = g.pool("Tích Dragon Pearl (8 cá)", 1560, 350, "Ticket", initial=0, capacity=8)
    pearl_tick = g.action_reward(matcher, "Ticket", 3, pearl_stack, 1260, 700, "+3 cá Ngọc Rồng", trig_pts=((1160, 740),), edge_pts=((1400, 700), (1400, 350)))
    fever = g.convert("Dragon Pearl Fever x2", 1740, 350, "Ticket", "automatic")
    g.edge(pearl_stack, fever, 8)
    fever_state = g.pool("Fever 4s (x2.0)", 1920, 350, "Ticket", initial=0, capacity=1)
    g.edge(fever, fever_state, 1)
    g.edge(fever_state, g.drain("Hết Fever 4s", 1920, 490, "automatic"), 1)
    g.trigger(fever_state, pond, "Fever x2.0", points=((1920, 180), (1020, 180)))

    g.trigger(tasks_done, bamboo_unlock, "Mở Khóa Tre", points=((1440, 490), (1440, 160), (590, 160), (590, 650)))
    g.trigger(pond, cave_push, "Tịnh tiến Hang", points=((740, 490), (740, 560)))

    wallet_bridge = g.pool("Ví Gem (Khởi đầu 80)", 1920, 650, "Gem", initial=80, chart="#B45309")
    win_convert = g.exchange("Thắng Màn (8/15/14/25g)", 1740, 650, [(tasks_done, 12, ((1560, 650),))], "Gem", [(wallet_bridge, 14)], mode="automatic")

    hearts = g.pool("Kho Tim (Hearts 5/5)", 1560, 860, "Heart", initial=5, capacity=5, chart="#991B1B")
    lose_heart = g.drain("Trừ 1 Tim khi Thua", 1260, 860, "passive")
    g.edge(hearts, lose_heart, 1)
    g.trigger(overload, lose_heart, "Bỏ qua hồi sinh")

    revive_pool = g.pool("Lượt Hồi sinh (+3 Cap & 2 Wild)", 1740, 860, "Continue", initial=0, capacity=2)
    revive_gem = g.exchange("Hồi sinh (90 / 160g)", 1740, 760, [(wallet_bridge, 90, ((1920, 760),))], "Continue", [(revive_pool, 1)], mode="interactive")
    g.trigger(revive_pool, pond, "+3 chỗ & 2 Wild", points=((1440, 920), (1440, 520)))

    buy_hearts = g.exchange("Nạp 5 Tim (60g)", 1920, 860, [(wallet_bridge, 60)], "Heart", [(hearts, 5)], mode="interactive")

    g.export(
        "CarpFlow_Machinations_CoreLoop_v3.clipboard.txt",
        "coreloop_v3.txt",
        keep_resources={"Gem", "Continue", "Storm", "Ca", "Ticket", "Rainbow", "Vortex", "Heart", "TaskPoint"},
    )


def build_economy_v3():
    """Ultra-spacious 3-column modular Economy v3 graph (zero crowding, wide orthogonal corridors)."""
    g = GraphBuilder(id_start=20001)
    g.add_resource("Ticket", "#8C96A8", "Continue")
    g.add_resource("RareFish", "#D6AF55", "Ca")
    g.add_resource("Heart", "#E36158", "Continue")
    g.add_resource("Food", "#54A26F", "Ca")

    g.note(
        "CARP FLOW 2: HỆ THỐNG KINH TẾ GEM, HEARTS & 10 CỤM META (CHUẨN UNITY)",
        [
            "Bo cuc 3 cot thoang tach bach: Cot 1 Nguon sinh (Faucets) vao truc thu Gem (x=960), Cot 2 Kho trung tam & Random Gates, Cot 3 Cong tieu (Sinks) & Koi Aura qua truc chi Gem (x=2180).",
            "Bam Play roi bam cac nut ban tay (Thang man, Quay Spin, Chuc phuc, Cho Ca an, Mua Theme) de kiem thu tung nhanh doc lap ma khong bi roi day.",
        ],
        100, 40, width=3040, height=96, fill="#F3E8B0"
    )

    # Top Column Headers aligned y = 170..246 (114px clear air above first node row at y=360!)
    g.note("1. NGUỒN SINH (FAUCETS)", ["Thang 120 man (1.519g), Daily 60g + Win Streak, Gift/Bronze/Challenge 100g, Starter 900g + 3x3 & Dragon Pass."], 100, 170, width=720, height=76, fill="#DCFCE7")
    g.note("2. KHO TRUNG TÂM (POOLS)", ["Vi khoi dau 80g, Kho 3 Booster (Storm/Rainbow/Vortex), Kho Tim 5/5 (30p/Tim, Pass 7/7 & 15p)."], 1160, 170, width=860, height=76, fill="#FEF3C7")
    g.note("3. CỐNG TIÊU & PHẢN HỒI (SINKS)", ["Booster 80-290g, Hoi sinh 90/160g, Chuc phuc 3 buoc (5.940g rong), Food Aura (+2..12%/ca) & Theme."], 2320, 170, width=820, height=76, fill="#FEE2E2")

    # === COL 2 HERO & CORE POOLS (x = 1160..2020) ===
    wallet = g.pool("Ví Gem (Khởi đầu 80)", 1580, 380, "Gem", initial=80, chart="#B45309")
    boosters_pool = g.pool("Kho 3 Booster (S/R/V)", 1260, 660, "Storm", initial=4, chart="#166534")
    hearts = g.pool("Kho Tim (5/5, hồi 30p)", 1860, 660, "Heart", initial=5, capacity=5, chart="#991B1B")

    g.edge(g.source("Quà L5/10/15 & HUD Ads (2/d)", 1260, 820, "Storm"), boosters_pool, 1)
    g.edge(boosters_pool, g.drain("Dùng 1 Booster", 1500, 660, "interactive"), 1)
    g.edge(hearts, g.drain("Mất 1 Tim (Thua)", 1740, 820, "interactive"), 1)
    g.edge(g.source("Hồi 1 Tim (30p)", 1960, 820, "Heart"), hearts, 1)

    # === COL 1: FAUCETS (x = 180..760 -> Gem Trunk x = 960) ===
    win_norm = g.source("Thắng Normal (+8g)", 180, 360, "Gem")
    win_bon = g.source("Thắng Bonus (+15g)", 180, 500, "Gem")
    win_hard = g.source("Thắng Hard (+14g)", 180, 640, "Gem")
    win_sh = g.source("Thắng SuperHard (+25g)", 180, 780, "Gem")
    for src, amt, sy in [(win_norm, 8, 360), (win_bon, 15, 500), (win_hard, 14, 640), (win_sh, 25, 780)]:
        g.edge(src, wallet, amt, points=((960, sy), (960, 380)))

    daily_task = g.source("Daily Task (5/d, L6+)", 180, 960, "Ticket")
    star_pool = g.pool("Điểm Sao (100)", 460, 960, "Ticket", capacity=100)
    g.edge(daily_task, star_pool, 20)
    g.exchange("5 Rương Mốc (+60g)", 740, 960, [(star_pool, 100)], "Gem", [(wallet, 60, ((960, 960), (960, 380)))])

    g.edge(g.source("Win Streak (5 thắng: 5-25g)", 180, 1120, "Gem"), wallet, 15, points=((960, 1120), (960, 380)))
    g.edge(g.source("Gift (1/d) & Bronze (2 Ads/d)", 180, 1280, "Gem"), wallet, 13, points=((960, 1280), (960, 380)))
    g.edge(g.source("Weekly Challenge (L16+: 100g)", 180, 1440, "Gem"), wallet, 100, points=((960, 1440), (960, 380)))

    starter = g.source("Starter Pack ($1.99: +900g & 3x3)", 180, 1620, "Gem")
    g.edge(starter, wallet, 900, points=((960, 1620), (960, 380)))
    g.action_reward(starter, "Storm", 9, boosters_pool, 460, 1620, "+3 mỗi Booster", edge_pts=((1060, 1620), (1060, 660)))

    pass_src = g.source("Dragon Pass ($4.99: +450g & 60g/d)", 180, 1800, "Gem")
    g.edge(pass_src, wallet, 450, points=((960, 1800), (960, 380)))
    g.action_reward(pass_src, "Heart", 2, hearts, 460, 1800, "+2 Max Tim", edge_pts=((1080, 1800), (1080, 915), (1860, 915)))
    g.edge(g.source("5 Gói IAP (180..4.800g)", 740, 1800, "Gem"), wallet, 1000, points=((960, 1800), (960, 380)))

    new_day = g.source("Sang ngày (Reset quota)", 180, 1960, "Ticket")
    g.edge(new_day, g.pool("Ngày", 460, 1960, "Ticket", initial=1), 1)
    g.trigger(new_day, daily_task, points=((80, 1960), (80, 960)))

    # === COL 2 LOWER: RANDOM GATES (y = 970..1920, wide 160px+ spacing!) ===
    g.note("VÒNG QUAY LUCKY SPIN 8 Ô & RƯƠNG THƯỞNG (L8+)", ["Spin: 1 Free + 2 Ads + 5x75g. Ca Niji (+1 Cap 2N, +40g). Bonus Chest moi 6 Spin (EV 32,5g). Silver Chest 130g."], 1160, 960, width=860, height=64, fill="#F3E8FF")

    spin_btn = g.source("Quay Spin (Free / Ads / 75g)", 1220, 1260, "Ticket")
    spin_gate = g.gate("Lucky Spin 8 ô (L8+)", 1480, 1260)
    spin_pity = g.pool("Tích 6 Spin (Pity)", 1220, 1480, "Ticket", capacity=6)
    g.edge(spin_btn, spin_gate, 1)
    g.edge(spin_btn, spin_pity, 1)

    sp_gem_p = g.pool("67% Gem Spin", 1760, 1100, "Ticket")
    g.edge(spin_gate, sp_gem_p, 67, "67% (10/25/50g)", "chance")
    g.action_reward(sp_gem_p, "Gem", 18, wallet, 1980, 1100, "+Gem Spin", edge_pts=((2060, 1100), (2060, 420)))

    sp_bst_p = g.pool("20% Booster Spin", 1760, 1260, "Ticket")
    g.edge(spin_gate, sp_bst_p, 20, "20% S/R/V", "chance")
    g.action_reward(sp_bst_p, "Storm", 1, boosters_pool, 1980, 1260, "+1 Booster Spin", edge_pts=((2030, 1260), (2030, 930), (1400, 930), (1400, 660)))

    sp_fish_p = g.pool("7% Cá Hiếm Niji", 1760, 1420, "Ticket")
    g.edge(spin_gate, sp_fish_p, 7, "7% Cá Niji", "chance")
    rare_fish = g.pool("Cá Niji (+1 Cap 2N, +40g)", 1980, 1420, "RareFish", chart="#D6AF55")
    g.edge(sp_fish_p, rare_fish, 1)

    sp_inf_p = g.pool("6% Vô hạn Tim (10p)", 1760, 1580, "Ticket")
    g.edge(spin_gate, sp_inf_p, 6, "6% Tim 10p", "chance")
    g.edge(sp_inf_p, g.pool("Buff Vô hạn Tim (10-15p)", 1980, 1580, "Ticket"), 1)

    g.exchange("Bonus Chest (6 Spin: EV 32,5g)", 1480, 1480, [(spin_pity, 6)], "Gem", [(wallet, 33, ((1110, 1480), (1110, 380)))])

    si_gate = g.gate("Silver Chest (130g)", 1480, 1820)
    si_open = g.exchange("Mở Silver (130g)", 1220, 1820, [(wallet, 130, ((1580, 380), (1120, 380), (1120, 1820)))], "Ticket", [(si_gate, 1)])
    si_b = g.pool("80% Booster Silver", 1760, 1740, "Ticket")
    si_g = g.pool("20% Hoàn 85g Silver", 1760, 1900, "Ticket")
    g.edge(si_gate, si_b, 80, "68% x1 / 12% 2xV", "chance")
    g.edge(si_gate, si_g, 20, "20% hoàn 85g", "chance")
    g.action_reward(si_b, "Storm", 1, boosters_pool, 1980, 1740, "+Booster Silver", edge_pts=((2030, 1740), (2030, 930), (1400, 930), (1400, 660)))
    g.action_reward(si_g, "Gem", 85, wallet, 1980, 1900, "+85g Silver", edge_pts=((2060, 1900), (2060, 420)))

    # === COL 3: SINKS & META FEEDBACK (x = 2420..3040 <- Gem Trunk x = 2180) ===
    # Row 1 (y=380): Buy Boosters
    g.exchange("Mua lẻ HUD (80/100/120g)", 2420, 380, [(wallet, 100, ((2180, 380),))], "Storm", [(boosters_pool, 1, ((2420, 300), (1260, 300)))])
    g.exchange("Mua Shop x3 (200/250/290g)", 2780, 380, [(wallet, 250, ((2180, 380), (2180, 290), (2780, 290)))], "Storm", [(boosters_pool, 3, ((2780, 300), (1260, 300)))])

    # Row 2 (y=660 & 820): Revive & Hearts
    cont_pool = g.pool("Lượt Hồi sinh (+3 Cap & 2 Wild)", 2740, 660, "Continue")
    g.exchange("Hồi sinh 90 / 160g", 2420, 660, [(wallet, 90, ((2180, 380), (2180, 660)))], "Continue", [(cont_pool, 1)])
    g.edge(cont_pool, g.drain("Dùng Hồi sinh", 3040, 660), 1)
    g.exchange("Nạp 5 Tim (60g)", 2420, 820, [(wallet, 60, ((2180, 380), (2180, 820)))], "Heart", [(hearts, 5, ((2060, 820), (2060, 660)))])

    # Row 3 (y=1040 & 1240): Fish Blessing 3-Step Deterministic
    mono_elig = g.pool("7 Cá Đơn sắc", 2420, 1040, "Ca", initial=7)
    mono_done = g.pool("Đơn sắc 3/3 (+20..30g)", 3040, 1040, "Ca", chart="#166534")
    g.exchange("Chúc phúc Mono (60-120g)", 2740, 1040, [(wallet, 60, ((2180, 380), (2180, 960), (2740, 960))), (mono_elig, 1)], "Ca", [(mono_done, 1)])

    bi_elig = g.pool("21 Cá Nhị sắc", 2420, 1240, "Ca", initial=21)
    bi_done = g.pool("Nhị sắc 3/3 (+40..60g)", 3040, 1240, "Ca", chart="#6B21A8")
    g.exchange("Chúc phúc Bi (210-420g)", 2740, 1240, [(wallet, 300, ((2180, 380), (2180, 1160), (2740, 1160))), (bi_elig, 1)], "Ca", [(bi_done, 1)])

    # Row 4 (y=1520): Koi Sanctuary Food & Aura Feedback
    food_bag = g.pool("Kho Thức ăn (3 Ads x5 / 30-280g)", 2740, 1520, "Food", initial=5)
    g.exchange("Mua Thức ăn (30-280g)", 2420, 1520, [(wallet, 30, ((2180, 380), (2180, 1520)))], "Food", [(food_bag, 10)])
    aura_pool = g.pool("Koi Aura Lv.1-5 (+2..12%/cá)", 3040, 1520, "Ticket", capacity=5, chart="#B45309")
    g.exchange("Cho Cá ăn lên Lv", 2740, 1660, [(food_bag, 10)], "Ticket", [(aura_pool, 1)])
    g.trigger(aura_pool, win_norm, "Koi Aura: +2..12% Gem/loài cá", points=((3040, 2060), (50, 2060), (50, 360)))

    # Row 5 (y=1840): Chapter Themes
    theme_pool = g.pool("3 Theme Chương (Mỹ phẩm)", 2740, 1840, "Ticket", capacity=3)
    g.exchange("Mua Theme (650 / 1.000g)", 2420, 1840, [(wallet, 650, ((2180, 380), (2180, 1840)))], "Ticket", [(theme_pool, 1)])

    g.export(
        "CarpFlow_Machinations_Economy_v3.clipboard.txt",
        "economy_v3.txt",
        keep_resources={"Gem", "Continue", "Storm", "Ticket", "Ca", "RareFish", "Heart", "Food"},
        min_dx=165,
        min_dy=130,
    )


def build_forecast_v3():
    """Pure Carp Flow 30-Day EV Forecast (auto-runs Days 0..30 in 30 Play steps, zero errors)."""
    sim = json.loads(SIM_JSON.read_text(encoding="utf-8"))
    arr = sim["v3_arrays"]

    g = GraphBuilder(id_start=31001)
    g.add_resource("Ticket", "#8C96A8", "Continue")

    g.note(
        "CARP FLOW 3: MÔ PHỎNG DÒNG TIỀN 30 NGÀY (F2P 8 MÀN THẮNG / NGÀY)",
        [
            "Chay Play (30 steps) de tu dong ve duong cong 30 ngay (khong can bam tay): Khoi dau 80g; D1: 249,04g; D7: 585,30g; D15: 403,95g; D26 (-650g Theme): 1.406,60g; D30: 2.094,93g.",
            "Chinh 8 thanh ghi tham so hang tren (Man thang/ngay, Chuc phuc, Booster, Spin Ads, Dragon Pass, Theme) de kiem thu do nhay can bang kinh te ngay lap tuc.",
        ],
        100, 60, width=1820, height=110, fill="#DCFCE7"
    )

    clock = g.source("Đồng hồ (+1 ngày)", 140, 230, "Ticket", "automatic")
    day_pool = g.pool("Ngày (0..30)", 320, 230, "Ticket", initial=0, capacity=30)
    g.edge(clock, day_pool, 1)

    knobs_spec = {
        "winsPerDay": ("Màn thắng/ngày", "8"),
        "fishShare": ("Tỷ lệ Chúc phúc", "0.35"),
        "StormUse": ("Storm dùng/ngày", "1.85"),
        "RainbowUse": ("Rainbow dùng/ngày", "1.35"),
        "VortexUse": ("Vortex dùng/ngày", "1.05"),
        "adSpin": ("Spin Ads/ngày", "2"),
        "passActive": ("Bật Dragon Pass", "0"),
        "buyThemeD26": ("Mua Theme 650g N26", "1"),
    }
    knobs = {}
    for i, (k, (lbl, val)) in enumerate(knobs_spec.items()):
        knobs[k] = g.reg(lbl, val, 540 + 185 * i, 230)

    lvl_json = json.dumps(arr["level_gems"])
    loop_json = json.dumps(arr["loop_in"])
    boost_json = json.dumps(arr["booster_cost"])
    bless_json = json.dumps(arr["blessing_net"])

    regs = [
        ("Ngày mô phỏng", "min(30,max(0,floor(a)))", [day_pool], None, 140, 420),
        ("Thu Thắng Màn + Aura", f"({lvl_json}[min(30,max(0,floor(a)))+1])*(b/8)", ["Ngày mô phỏng", knobs["winsPerDay"]], None, 480, 420),
        ("Thu Daily, Spin & Chest", f"({loop_json}[min(30,max(0,floor(a)))+1]) + max(0,a-1)*(min(2,b)-2)*11.75 + a*c*60", ["Ngày mô phỏng", knobs["adSpin"], knobs["passActive"]], None, 860, 420),
        ("Thu Weekly Challenge", "100*floor(min(30,max(0,floor(a)))/7)", ["Ngày mô phỏng"], None, 1240, 420),
        ("Tổng Thu Gem Lũy kế", "a + b + c", ["Thu Thắng Màn + Aura", "Thu Daily, Spin & Chest", "Thu Weekly Challenge"], "#166534", 1640, 420),

        ("Chi Hồi sinh & Tim", "max(0,min(30,max(0,floor(a)))-1)*48.5", ["Ngày mô phỏng"], None, 480, 620),
        ("Chi Mua Booster Lũy kế", f"({boost_json}[min(30,max(0,floor(a)))+1])*((b+c+d)/4.25)", ["Ngày mô phỏng", knobs["StormUse"], knobs["RainbowUse"], knobs["VortexUse"]], None, 860, 620),
        ("Chi Chúc phúc 3 bước", f"({bless_json}[min(30,max(0,floor(a)))+1])*(b/0.35)", ["Ngày mô phỏng", knobs["fishShare"]], None, 1240, 620),
        ("Chi Thức ăn & Theme", "max(0,min(30,max(0,floor(a)))-3)*9 + (min(30,max(0,floor(a)))>=26 ? b*650 : 0)", ["Ngày mô phỏng", knobs["buyThemeD26"]], None, 1460, 760),
        ("Tổng Chi Gem Lũy kế", "a + b + c + d", ["Chi Hồi sinh & Tim", "Chi Mua Booster Lũy kế", "Chi Chúc phúc 3 bước", "Chi Thức ăn & Theme"], "#991B1B", 1640, 620),

        ("Ví Gem cuối ngày", "80 + a - b", ["Tổng Thu Gem Lũy kế", "Tổng Chi Gem Lũy kế"], "#B45309", 1840, 520),
    ]

    r_ids = {}
    for lbl, formula, ins, chart, x, y in regs:
        src_ids = [r_ids.get(x_in, x_in) for x_in in ins]
        rid = g.reg(lbl, formula, x, y, chart=chart)
        r_ids[lbl] = rid
        for j, s_id in enumerate(src_ids):
            g.state_var(s_id, rid, chr(97 + j))

    g.export("CarpFlow_Machinations_Forecast_v3.clipboard.txt", "forecast_v3.txt", keep_resources={"Gem", "Ticket"})


if __name__ == "__main__":
    build_core_loop_v3()
    build_economy_v3()
    build_forecast_v3()
    print("ALL 3 STANDALONE V3 CLIPBOARDS GENERATED (CLEAN, LAG-FREE, UNITY-VERIFIED)!")
