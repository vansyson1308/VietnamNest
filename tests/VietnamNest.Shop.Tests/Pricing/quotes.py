#!/usr/bin/env python3
"""Works out forty quotes by hand and sixty drawn by lot, in exact fractions, and writes quotes.json for QuotesByHandTests.

The prices below are typed in from the market studies, and every rule is written here anew from what a shop
would do on paper. Nothing is taken from the program under test. Run from this folder: python3 quotes.py
"""
import json
import math
import random
from fractions import Fraction as F
from pathlib import Path

QUOTES = []


def half_up(x, places=0):
    scale = 10**places
    return F(math.floor(F(x) * scale + F(1, 2)), scale)


def dong(x):
    return int(half_up(x))


# --- Prices ---------------------------------------------------------------------------------------

# Id: family, thickness, density, dong per kg, or None and the price of one 1220 x 2440 sheet.
SHEETS = {
    "thep-2": ("steel", 2, F("7.85"), 15_000, None),
    "thep-3": ("steel", 3, F("7.85"), 15_000, None),
    "thep-4": ("steel", 4, F("7.85"), 15_000, None),
    "thep-6": ("steel", 6, F("7.85"), 15_000, None),
    "inox-304-2b-1": ("stainless", 1, F("7.93"), 70_000, None),
    "inox-304-2b-2": ("stainless", 2, F("7.93"), 70_000, None),
    "nhom-5052-2": ("aluminum", 2, F("2.68"), 90_000, None),
    "mica-trong-3": ("acrylic", 3, None, None, 852_000),
    "mica-sua-3": ("acrylic", 3, None, None, 892_000),
    "mica-sua-5": ("acrylic", 5, None, None, 1_461_000),
    "mica-mau-2": ("acrylic", 2, None, None, 673_000),
    "formex-5": ("formex", 5, None, None, 135_000),
    "formex-10": ("formex", 10, None, None, 280_000),
    "alu-3": ("alu", 3, None, None, 864_000),
    "inox-304-0.6": ("stainless", F("0.6"), F("7.93"), 70_000, None),
    "ton-1.0": ("steel", 1, None, None, 539_000),
    "mdf-5": ("wood", 5, None, None, None),
}
SIZE = {"steel": (1250, 2500), "stainless": (1220, 2440), "aluminum": (1250, 2500)}
SIZE_OF = {"ton-1.0": (1200, 2400)}

# Family: thickness, per meter, per pierce, meters per minute, seconds a pierce.
CUTS = {
    "steel": [(1, 4_500, 300, 13, F("0.2")), (2, 4_500, 300, F("6.5"), F("0.3")), (3, 6_000, 500, F("3.75"), F("0.5")),
              (5, 10_000, 850, F("2.5"), 1), (6, 11_000, 900, 2, F("1.5"))],
    "stainless": [(F("0.5"), 5_000, 350, 30, F("0.2")), (1, 7_000, 350, 30, F("0.2")), (2, 8_000, 750, F("10.5"), F("0.3"))],
    "aluminum": [(1, 8_000, 350, 21, F("0.2")), (2, 9_000, 750, F("9.5"), F("0.3"))],
    "acrylic": [(2, 6_500, 0, F("1.2"), F("0.3")), (3, 10_000, 0, F("0.9"), F("0.5")), (5, 15_000, 0, F("0.48"), 1)],
    "formex": [(5, 5_100, 0, F("0.8"), 3), (10, 8_000, 0, F("0.4"), 5)],
    "alu": [(3, 4_800, 0, F("1.1"), 3)],
    "wood": [(3, 2_500, 0, 1, F("0.5")), (18, 8_000, 0, F("0.12"), 4)],
}
FIBER = ("steel", "stainless", "aluminum")
HOUR = {True: 250_000, False: 130_000}
TIERS = [(2_500_000, F("12.5")), (1_500_000, 10), (1_000_000, F("7.5")), (500_000, 5), (0, 0)]


def cut_rate(family, thickness):
    rows = CUTS[family]
    for row in rows:
        if row[0] == thickness:
            return row[1:]
    low = max((row for row in rows if row[0] < thickness), key=lambda row: row[0])
    high = min((row for row in rows if row[0] > thickness), key=lambda row: row[0])
    share = F(thickness - low[0]) / F(high[0] - low[0])
    mixed = [a + (b - a) * share for a, b in zip(map(F, low[1:]), map(F, high[1:]))]
    return dong(mixed[0]), dong(mixed[1]), mixed[2], mixed[3]


def sheet_price(material, width, length):
    """One sheet of any size: by weight, or its share of the listed sheet."""
    _, thickness, density, per_kg, listed = SHEETS[material]
    if per_kg:
        return F(width * length * thickness) * density / 10**6 * per_kg
    w, h = SIZE_OF.get(material, (1220, 2440))
    return F(listed * width * length, w * h)


# --- Cutting jobs ---------------------------------------------------------------------------------


def laser(name, items, charge, sheets=None, rush=False, vat=10, minimum=200_000, waste=15, extras=(), kept=()):
    """items: material, count, outline width and height, then holes as (width, height). kept: leftovers (material, value)."""
    order = []
    for material, *_ in items:
        if material not in order:
            order.append(material)
    work, goods, cost = [], [], F(0)
    for material in order:
        family, thickness = SHEETS[material][:2]
        per_meter, per_pierce, speed, pause = cut_rate(family, thickness)
        mine = [item for item in items if item[0] == material]
        meters = sum(F(count) * 2 * (w + h + sum(a + b for a, b in holes)) for _, count, w, h, *holes in mine) / 1000
        pierces = sum(count * (1 + len(holes)) for _, count, w, h, *holes in mine)
        area = sum(F(count) * (w * h - sum(a * b for a, b in holes)) for _, count, w, h, *holes in mine)
        work.append(dong(max(F(1, 100), half_up(meters, 2)) * per_meter))
        if per_pierce:
            work.append(pierces * per_pierce)
        hours = (meters / speed * 60 + pierces * pause) / 3600 * F("1.3")
        cost += hours * HOUR[family in FIBER] * F("1.3")
        if charge == "supplied":
            continue
        opened = sum(dong(sheet_price(material, w, h)) * n for m, w, h, n in sheets or [] if m == material)
        opened_cost = max(0, opened - sum(value for m, value in kept if m == material))
        if charge == "whole":
            for m, w, h, n in sheets:
                if m == material:
                    goods.append(n * dong(dong(sheet_price(m, w, h)) * F("1.1")))
            cost += opened
            continue
        with_waste = area * (1 + F(waste, 100))
        if SHEETS[material][3]:
            quantity = with_waste * thickness * SHEETS[material][2] / 10**6
            each = F(SHEETS[material][3])
        else:
            quantity = with_waste / 10**6
            each = sheet_price(material, 1000, 1000)
        goods.append(dong(max(F(1, 100), half_up(quantity, 2)) * dong(each * F("1.1"))))
        cost += opened_cost if sheets else quantity * each
    cost += 50_000 * F("1.3")
    if rush:
        work.append(dong(F(sum(work)) * F(20, 100)))
    lines = work + goods + [amount for _, amount, _ in extras]
    cost += sum(each for _, _, each in extras)
    reached = next(percent for start, percent in TIERS if sum(work) >= start)
    if sum(lines) - sum(work) * F(reached) / 100 < minimum:
        reached = 0
    discount = dong(sum(work) * F(reached) / 100)
    if sum(lines) < minimum:
        lines.append(minimum - sum(lines))
    add(name, lines, reached, discount, vat, cost, kind="laser", charge=charge, rush=rush, minimum=minimum, waste=waste,
        items=[dict(material=m, count=c, width=w, height=h, holes=holes) for m, c, w, h, *holes in items],
        sheets=[dict(material=m, width=w, length=h, count=n) for m, w, h, n in sheets or []],
        kept=[dict(material=m, value=v) for m, v in kept], extras=[list(extra) for extra in extras])


def add(name, lines, percent, discount, vat, cost, **given):
    before = sum(lines) - discount
    tax = dong(F(before * (vat or 0), 100))
    QUOTES.append(dict(name=name, vat=vat, **given, lines=lines, discountPercent=float(percent), discount=discount,
                       beforeTax=before, tax=tax, total=before + tax, words=in_words(before + tax), cost=float(cost)))


# --- Signs ----------------------------------------------------------------------------------------

RETURN_COIL = {"mica-sang-nhom": [(40, 14_500), (50, 18_000), (60, 21_500), (80, 29_000), (100, 36_000)]}
RETURN_SHEET = {"mica-sang-formex": "formex-5", "inox-mat-mica": "inox-304-0.6", "ton-khong-den": "ton-1.0"}
SQUARE_METER = {"mica-sang-formex": 2_200_000, "mica-sang-nhom": 2_600_000, "inox-mat-mica": 3_800_000,
                "ton-khong-den": 1_500_000, "mica-formex": 950_000}
CENTIMETER = {"mica-sang-formex": 12_000, "mica-sang-nhom": 14_000, "inox-mat-mica": 18_000, "ton-khong-den": 10_000,
              "mica-formex": 6_000}
LETTER = {
    "mica-sang-formex": [(150, 120_000), (225, 220_000), (375, 400_000), (550, 775_000)],
    "mica-sang-nhom": [(150, 141_000), (225, 259_000), (375, 470_000), (550, 911_000)],
    "inox-mat-mica": [(150, 185_000), (225, 320_000), (375, 580_000), (550, 1_200_000)],
    "ton-khong-den": [(200, 120_000), (325, 230_000), (475, 520_000), (650, 950_000)],
}
PLUS_POWER = ("mica-sang-formex", "mica-sang-nhom")
SUPPLY = {"nguon-12v5a": 90_000, "nguon-12v10a": 140_000, "nguon-12v20a": 220_000, "nguon-12v33a": 350_000}


def sign(name, kind, letters, parts, returns, depth, leds, supplies, method, trade=False, copies=1, vat=10, panel=None,
         extras=()):
    """letters: (width, height) blocks 50 apart. parts: (material, width, height, count) for one copy."""
    height = max(h for _, h in letters)
    width = sum(w for w, _ in letters) + 50 * (len(letters) - 1)
    step = (lambda price, to: dong(F(price) * F("0.72") / to) * to) if trade else (lambda price, to: price)

    materials, work = [], []
    for material in dict.fromkeys(part[0] for part in parts):
        area = sum(F(w * h * n) for m, w, h, n in parts if m == material) * copies
        materials.append(area * F("1.15") / 10**6 * dong(sheet_price(material, 1000, 1000)))
    side = sum(returns)
    if kind in RETURN_COIL:
        per_meter = next(price for high, price in RETURN_COIL[kind] if high >= depth)
        materials.append(F(side * copies, 1000) * per_meter)
    elif kind in RETURN_SHEET and side:
        materials.append(F(side * depth * copies) * F("1.15") / 10**6 * dong(sheet_price(RETURN_SHEET[kind], 1000, 1000)))
    materials.append(F(leds * copies * 1_200))
    power = sum(SUPPLY[supply] * count for supply, count in supplies)
    materials.append(F(power * copies))

    for fiber in (True, False):
        hours = F(0)
        for material in dict.fromkeys(part[0] for part in parts):
            family, thickness = SHEETS[material][:2]
            if (family in FIBER) != fiber:
                continue
            _, _, speed, pause = cut_rate(family, thickness)
            meters = sum(F(2 * (w + h) * n, 1000) for m, w, h, n in parts if m == material)
            hours += (meters / speed * 60 + sum(n for m, _, _, n in parts if m == material) * pause) / 3600
        work.append(hours * F("1.3") * copies * HOUR[fiber])
    meters = F(side * copies, 1000)
    work.append(F(100_000))
    work.append(F(panel[0] * panel[1] * copies, 10**6) * 120_000 if panel else F(0))
    work.append(meters * {"mica-sang-formex": 15_000, "mica-sang-nhom": 15_000, "inox-mat-mica": 30_000,
                          "ton-khong-den": 20_000}.get(kind, 0))
    work.append(meters * (8_000 if kind == "ton-khong-den" else 0))
    work.append(meters * 1_500)
    work.append(F(len(letters) * copies * 15_000))
    work.append(F(leds * copies * 700))
    work.append(F(60_000 * copies))
    labor = sum(map(dong, work))
    cost = sum(map(dong, materials)) + labor + dong(labor * F(30, 100))

    if method == "m2":
        price = F(width * height, 10**6) * step(SQUARE_METER[kind], 1000)
    elif method == "cm":
        price = F(sum(h for _, h in letters), 10) * step(CENTIMETER[kind], 100)
    elif method == "letter":
        price = F(sum([p for start, p in LETTER[kind] if h >= start][-1] if not trade else
                      step([p for start, p in LETTER[kind] if h >= start][-1], 1000) for _, h in letters))
        price += power if kind in PLUS_POWER else 0
    if method == "margin":
        unit = math.ceil(F(cost * 10, 7) / (1000 * copies)) * 1000
    else:
        if panel:
            price += F(panel[0] * panel[1], 10**6) * step(600_000, 1000)
        unit = dong(price / 1000) * 1000
    add(name, [unit * copies] + [amount for _, amount, _ in extras], 0, 0, vat,
        cost + sum(each for _, _, each in extras), kind="sign", construction=kind, letters=letters, depth=depth,
        parts=[dict(material=m, width=w, height=h, count=n) for m, w, h, n in parts], returns=returns, leds=leds,
        supplies=[list(supply) for supply in supplies], method=method, trade=trade, copies=copies, panel=panel,
        extras=[list(extra) for extra in extras])


# --- Amounts in words -----------------------------------------------------------------------------


def in_words(number):
    """Reads digit by digit from the left, unlike the program, which splits groups of three."""
    names = "không một hai ba bốn năm sáu bảy tám chín".split()
    digits = str(number)
    words = []
    for i, digit in enumerate(digits):
        place, group = (len(digits) - 1 - i) % 3, (len(digits) - 1 - i) // 3
        whole = digits[max(0, len(digits) - 3 * (group + 1)):len(digits) - 3 * group]
        if int(whole) == 0:
            if place == 0 and group == 3 and words:
                words.append("tỷ")
            continue
        value = int(digit)
        before = digits[i - 1] if i and place < 2 else None
        if place == 2:
            words += [names[value], "trăm"]
        elif place == 1:
            words += [] if value == 0 and digits[i + 1] == "0" else ["lẻ"] if value == 0 else ["mười"] if value == 1 else [names[value], "mươi"]
        elif value:
            tens = int(before) if before else 0
            words.append("lăm" if value == 5 and tens else "mốt" if value == 1 and tens > 1 else
                         "tư" if value == 4 and tens > 1 else names[value])
        if place == 0 and group:
            words.append({1: "nghìn", 2: "triệu", 3: "tỷ"}[group])
    text = " ".join(words) + (" đồng chẵn" if number % 1000 == 0 else " đồng")
    return text[0].upper() + text[1:]


# --- The forty quotes -----------------------------------------------------------------------------


def laser_quotes():
    base = ("thep-3", 200, 100, (40, 40))

    def of(count, material="thep-3", w=200, h=100, *holes):
        return (material, count, w, h, *(holes or ((40, 40),)))

    laser("one plate, minimum", [of(1)], "used")
    laser("one tiny piece", [("mica-trong-3", 1, 50, 50)], "used", minimum=0)
    laser("ten plates, used area", [of(10)], "used")
    laser("fifty plates, used area, a sheet opened", [of(50)], "used", [("thep-3", 1250, 2500, 1)], kept=[("thep-3", 600_000)])
    laser("forty plates, whole sheet", [of(40)], "whole", [("thep-3", 1250, 2500, 1)])
    laser("two hundred plates, three sheets", [of(200)], "whole", [("thep-3", 1250, 2500, 3)], vat=8)
    laser("mixed sheet sizes", [of(330, "thep-2", 250, 180)], "whole",
          [("thep-2", 1250, 2500, 2), ("thep-2", 1500, 3000, 3)])
    laser("rush", [of(37, "inox-304-2b-1", 145, 87, (12, 12), (12, 12), (31, 9))], "used", rush=True)
    laser("rush, stainless, whole", [of(64, "inox-304-2b-2", 310, 155, (20, 20), (18, 65))], "whole",
          [("inox-304-2b-2", 1220, 2440, 2)], rush=True)
    laser("customer's sheet", [of(25, "thep-6", 220, 220, (60, 60), (18, 18), (18, 18), (18, 18), (18, 18))], "supplied")
    laser("customer's sheet, rush, no tax line", [of(12, "mdf-5", 333, 121, (25, 45))], "supplied", rush=True, vat=None)
    laser("between two thicknesses", [of(15, "thep-4", 177, 93, (41, 17))], "used", vat=0)
    laser("three materials", [of(6), of(9, "mica-trong-3", 210, 148, (35, 35)), of(4, "inox-304-2b-1", 99, 61, (10, 10))], "used")
    laser("materials that alternate", [of(5, "mica-sua-5", 120, 80, (15, 15)), of(7), of(3, "mica-sua-5", 75, 75, (20, 20))], "used", vat=8)
    laser("aluminum", [of(18, "nhom-5052-2", 263, 114, (33, 21), (33, 21))], "used")
    laser("alu panels, whole", [of(8, "alu-3", 1100, 560, (300, 120))], "whole", [("alu-3", 1220, 2440, 2)])
    laser("formex", [of(50, "formex-5", 95, 95, (30, 30))], "used", vat=None)
    laser("first tier by a hair", [("mica-trong-3", 50, 300, 200)], "used")
    laser("just under the first tier", [("mica-trong-3", 50, 300, 199)], "used")
    laser("highest tier", [of(500, "inox-304-2b-1", 120, 90, (20, 20), (20, 20))], "whole", [("inox-304-2b-1", 1220, 2440, 3)])
    laser("discount stops at the minimum", [("mica-trong-3", 50, 300, 200)], "supplied", minimum=490_000)
    laser("typed lines", [of(10)], "used", extras=[("Chấn 4 đường", 80_000, 35_000), ("Sơn tĩnh điện", 455_500, 300_000)])
    laser("typed line lifts it over the minimum", [of(2)], "used", extras=[("Giao hàng", 180_000, 120_000)], vat=8)
    laser("no waste", [of(21, "thep-6", 150, 75, (22, 22))], "used", waste=0, vat=0)
    laser("odd tax", [of(13, "inox-304-2b-1", 137, 83, (11, 7))], "used", vat=8, minimum=0)
    laser("leftover brought back, whole sheet", [of(30, "mica-sua-3", 180, 120, (25, 25))], "whole",
          [("mica-sua-3", 1220, 2440, 1)], kept=[("mica-sua-3", 400_000)])


def sign_quotes():
    five = [(210, 300), (180, 300), (230, 300), (195, 300), (205, 300)]

    def lit(letters):
        return [("mica-sua-3", sum(w for w, _ in letters), max(h for _, h in letters), 1),
                ("formex-5", sum(w for w, _ in letters), max(h for _, h in letters), 1)]

    lit_five = dict(parts=lit(five), returns=[1450, 1300, 1720, 1655, 1500], leds=62)
    for trade in (False, True):
        who = "trade" if trade else "retail"
        sign(f"acrylic, by the m2, {who}", "mica-sang-formex", five, depth=50, supplies=[("nguon-12v5a", 1)], method="m2",
             trade=trade, **lit_five)
        sign(f"acrylic, by the cm, {who}", "mica-sang-nhom", five, depth=50, supplies=[("nguon-12v10a", 1)], method="cm",
             trade=trade, vat=8, **lit_five)
        sign(f"acrylic, by the letter, {who}", "mica-sang-formex", [(330, 500), *five], depth=60,
             supplies=[("nguon-12v10a", 1), ("nguon-12v5a", 1)], method="letter", trade=trade, copies=2, vat=None, **lit_five)
        sign(f"stainless, cost and margin, {who}", "inox-mat-mica", five,
             parts=[("inox-304-0.6", 1020, 300, 1), ("mica-sua-3", 1000, 290, 1), ("formex-5", 1000, 290, 1)],
             returns=[1450, 1300, 1720, 1655, 1500], depth=50, leds=62, supplies=[("nguon-12v5a", 1)], method="margin", trade=trade)
    sign("painted steel, by the letter", "ton-khong-den", [(300, 400), (280, 400), (310, 640)],
         parts=[("ton-1.0", 890, 500, 1)], returns=[2100, 1900, 2650], depth=40, leds=0, supplies=[], method="letter",
         extras=[("Lắp đặt, có giàn giáo", 650_000, 400_000)])
    sign("flat letters, three signs", "mica-formex", [(75, 100)] * 9, parts=[("mica-mau-2", 675, 100, 1), ("formex-10", 675, 100, 1)],
         returns=[], depth=0, leds=0, supplies=[], method="cm", copies=3, vat=8)
    sign("flat letters, three signs, margin", "mica-formex", [(75, 100)] * 9,
         parts=[("mica-mau-2", 675, 100, 1), ("formex-10", 675, 100, 1)], returns=[], depth=0, leds=0, supplies=[],
         method="margin", copies=3, vat=0)
    sign("with a panel behind", "mica-sang-nhom", five, depth=80, supplies=[("nguon-12v10a", 1)], method="m2",
         panel=[3000, 900], **dict(lit_five, parts=lit(five) + [("alu-3", 1200, 900, 2), ("alu-3", 600, 900, 1)]))
    sign("with a panel behind, trade", "mica-sang-nhom", five, depth=80, supplies=[("nguon-12v10a", 1)], method="letter",
         panel=[3000, 900], trade=True, **dict(lit_five, parts=lit(five) + [("alu-3", 1000, 900, 3)]))
    sign("stainless, big letters", "inox-mat-mica", [(480, 700), (455, 700), (520, 700)],
         parts=[("inox-304-0.6", 1455, 700, 1), ("mica-sua-3", 1430, 690, 1), ("formex-5", 1430, 690, 1)],
         returns=[3800, 3350, 4210], depth=80, leds=210, supplies=[("nguon-12v20a", 1)], method="letter",
         extras=[("Khung sắt hộp", 1_850_000, 1_200_000), ("Hẹn giờ", 165_000, 90_000)])


def drawn_quotes(count=60):
    """Jobs drawn by lot, sizes to half a millimeter, so that amounts end in every kind of half."""
    lot = random.Random(2701)
    sizes = {"thep-2": [(1250, 2500), (1500, 3000)], "thep-3": [(1250, 2500), (1500, 6000)], "thep-6": [(2000, 6000)],
             "inox-304-2b-1": [(1220, 2440), (1000, 2000)], "nhom-5052-2": [(1250, 2500)], "mica-sua-5": [(1220, 2440)],
             "mica-trong-3": [(1220, 2440)], "alu-3": [(1220, 2440)], "formex-5": [(1220, 2440)]}
    for number in range(1, count + 1):
        materials = lot.sample(list(sizes), lot.choice([1, 1, 2, 3]))
        items = []
        for _ in range(lot.randint(1, 12)):
            width, height = (F(lot.randint(160, 900), 2) for _ in range(2))
            holes = [(F(lot.randint(4, 40), 2), F(lot.randint(4, 70), 2)) for _ in range(lot.randint(0, 3))]
            items.append((lot.choice(materials), lot.randint(1, 60), width, height, *holes))
        used = list(dict.fromkeys(item[0] for item in items))
        charge = lot.choice(["used", "used", "whole", "whole", "supplied"])
        sheets = [(m, *lot.choice(sizes[m]), lot.randint(1, 4)) for m in used] if charge == "whole" else None
        extras = [(f"Việc thêm {i + 1}", lot.randint(20_000, 900_000), lot.randint(0, 15_000))
                  for i in range(lot.randint(0, 2))]
        laser(f"drawn by lot {number:02}", items, charge, sheets, lot.random() < 0.3, lot.choice([None, 0, 8, 10]),
              lot.choice([0, 200_000, 1_000_000]), lot.choice([0, 10, 15, 17]), extras)


if __name__ == "__main__":
    laser_quotes(), sign_quotes()
    assert len(QUOTES) == 40
    drawn_quotes()
    assert in_words(18_601_000) == "Mười tám triệu sáu trăm lẻ một nghìn đồng chẵn"
    assert in_words(1_000_005_021) == "Một tỷ không trăm lẻ năm nghìn không trăm hai mươi mốt đồng"
    text = ",\n".join(json.dumps(quote, ensure_ascii=False, default=float) for quote in QUOTES)
    (Path(__file__).parent / "quotes.json").write_text(f"[\n{text}\n]\n", encoding="utf-8")
    print(len(QUOTES), "quotes")
