"""Convert common Thai cardinal numbers, without invoking the language model."""
import re

DIGITS = dict(zip(("ศูนย์", "หนึ่ง", "สอง", "สาม", "สี่", "ห้า", "หก", "เจ็ด", "แปด", "เก้า"), range(10)))
DIGITS["เอ็ด"] = 1
PLACES = {"สิบ": 10, "ร้อย": 100, "พัน": 1000, "หมื่น": 10000, "แสน": 100000}
TOKEN = "|".join(sorted([*DIGITS, *PLACES, "ยี่", "ล้าน"], key=len, reverse=True))
DECIMAL_DIGIT = "|".join(word for word in DIGITS if word != "เอ็ด")
NUMBER = re.compile(r"(?:" + TOKEN + r")(?:[ \t]*(?:" + TOKEN + r"))*"
                    r"(?:[ \t]*จุด[ \t]*(?:" + DECIMAL_DIGIT + r")(?:[ \t]*(?:" + DECIMAL_DIGIT + r"))*)?")
TOKENS = re.compile(TOKEN + "|จุด")
PROTECTED = re.compile("หนึ่งเดียว|สองแถว|สองจิตสองใจ|สามัญ|สามัคคี|สามี|สี่เหลี่ยม|หกคะเมน|เก้าอี้|พันธุ์|พันธ|พันกัน|ร้อยเรียง|ร้อยกรอง|ร้อยละ|แสนดี|ล้านนา|สิบตำรวจ|สิบเอก")
QUANTITY = re.compile(r"^(?:คน|ตัว|อัน|ครั้ง|วัน|เดือน|ปี|บาท|เปอร์เซ็นต์|มิลลิกรัม|กรัม|กิโล|เมตร|เซนติเมตร|โมง|นาที|วินาที|เม็ด|ขวด|หลอด|ยูนิต|หน่วย|เท่า|ข้อ|ราย|เล่ม|ชิ้น|ชุด)")
PREFIX = re.compile(r"(?:จำนวน|ราคา|อายุ|น้ำหนัก|สูง|ครั้งที่|วันที่|ข้อที่|เบอร์|ขนาด|ประมาณ|อีก|มี|เป็น)$")


def integer(tokens):
    if not tokens:
        return None
    if "ล้าน" in tokens:
        i = len(tokens) - 1 - tokens[::-1].index("ล้าน")
        left = integer(tokens[:i]) if i else 1
        right = integer(tokens[i + 1:]) if i + 1 < len(tokens) else 0
        if left is None or right is None or right >= 1000000:
            return None
        return left * 1000000 + right
    total, pending, last = 0, None, 1000000
    for word in tokens:
        if word in DIGITS or word == "ยี่":
            if pending is not None:
                return None
            pending = word
        elif word in PLACES:
            place = PLACES[word]
            if place >= last or pending in ("เอ็ด", "ศูนย์") or (pending == "ยี่" and place != 10):
                return None
            if pending is None and place != 10 and total:
                return None
            total += (2 if pending == "ยี่" else DIGITS.get(pending, 1)) * place
            pending, last = None, place
        else:
            return None
    if pending == "ยี่" or (pending == "เอ็ด" and not total):
        return None
    return total + DIGITS.get(pending, 0)


def normalize_numbers(text):
    protected = [m.span() for m in PROTECTED.finditer(text)]

    def replace(match):
        start, end = match.span()
        if any(start < b and end > a for a, b in protected):
            return match.group()
        before, after = text[:start], text[end:]
        if (before and before[-1].isdigit()) or (after and (after[0].isdigit() or after[0] in "ะัาำิีึืุู็่้๊๋์ํ")):
            return match.group()
        tokens = TOKENS.findall(match.group())
        if len(tokens) == 1:
            left_boundary = not before or not before[-1].isalnum()
            right_boundary = not after or not after[0].isalnum()
            if not (left_boundary and right_boundary or QUANTITY.match(after) or PREFIX.search(before)):
                return match.group()
        parts = [[]]
        for token in tokens:
            if token == "จุด":
                parts.append([])
            else:
                parts[-1].append(token)
        if len(parts) > 2:
            return match.group()
        value = integer(parts[0])
        if value is None:
            return match.group()
        if len(parts) == 2:
            if not parts[1] or any(t not in DIGITS or t == "เอ็ด" for t in parts[1]):
                return match.group()
            return str(value) + "." + "".join(str(DIGITS[t]) for t in parts[1])
        return str(value)
    return NUMBER.sub(replace, text)
