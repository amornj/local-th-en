"""Thai Unicode and common repetition cleanup shared by offline ASR."""
import re
import unicodedata

# Only known reduplicated words: a generic repeated-substring regex corrupts
# ordinary words such as นานา, สรร, บรรยาย and number phrases such as สองสอง.
REPEATED_WORDS = tuple(sorted('มาก น้อย เร็ว ช้า ดี เบา ดัง ค่อย บ่อย จริง เด็ก เพื่อน ทุก ต่าง ใกล้ ไกล ใหม่ เก่า เล็ก ใหญ่ สวย ง่าย ยาก นาน สด ร้อน เย็น สูง ต่ำ ลึก ตื้น หนา บาง ห่าง แน่น เต็ม ตรง ชัด พอ เรื่อย เกือบ เฉย อยู่ ไป มา ขาว ดำ แดง เขียว'.split(), key=len, reverse=True))
_repeated = re.compile('(' + '|'.join(map(re.escape, REPEATED_WORDS)) + r')(?:\s*\1)+(?:\s*ๆ)?')


def normalize(text):
    text = re.sub(r'^\s*<(?:th-TH|th-mix)>\s*', '', text)
    if re.search(r'<[^>]+>', text):
        raise ValueError('Unexpected model control token')
    text = ' '.join(unicodedata.normalize('NFC', text).replace('\u0e4d\u0e32', '\u0e33').split())
    return _repeated.sub(lambda match: match[1] + 'ๆ', text)

