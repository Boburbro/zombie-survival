# Hisobot – Zombie Survival

## Nima qilindi
Variant C: o'z g'oyam (co-op zombi omon qolish). Qo'llanma sifatida faqat loyiha dizayn hujjati (PDF) ishlatildi; hamma kod va sahnalar noldan yozildi.

## O'zim qo'shgan imkoniyatlar
Team Revival, Generator Repair, Team Scoreboard, Dynamic Weather, bolta, minixarita, protsedural ovozlar (README'ga qarang).

## Uchragan muammolar va yechimlar
| Muammo | Yechim |
|---|---|
| NGO 3.x da `GlobalObjectIdHash` runtime'da ochiq emas | `PrefabIdHash` ishlatildi |
| Skript orqali yaratilgan prefablarda NetworkObject hash 0 | Builder hash'ni majburan yangilaydi, `Verify Build` tekshiradi |
| NavMesh'ni klientlarda ham qurish kerakmi | Sahna yuklanganda hamma tomonda quriladi (tez), AI faqat serverda |
| Filled Image manba sprite'siz ishlamaydi | Ko'rsatkichlar anchor orqali boshqariladi |
| Lobbi ma'lumoti sahna almashganda yo'qolishi | SessionManager sahnaga bog'lanmagan holda spawn qilinadi |

## Sinov natijalari (avtomatik, haqiqatan bajarilgan)
Linux build, `-batchmode` da, **2 ta alohida jarayon** (Host + Client, 127.0.0.1):

| Sinov | Natija |
|---|---|
| Host sessiya ochadi, lobbi | O'tdi |
| Client IP orqali ulanadi, lobbi ro'yxatini ko'radi | O'tdi |
| Ready → Start → ikkala o'yinchi paydo bo'ladi | O'tdi (ikkala jarayonda 2 o'yinchi) |
| Zombilar Host'da paydo bo'ladi va Client'da ko'rinadi | O'tdi |
| Zombi Client'da harakatlanadi (sinxron) | O'tdi (4 soniyada ~7.5 m) |
| Buyumlar (21 ta) Client'da ko'rinadi | O'tdi |
| Konsolda xato | 0 ta (ikkala jarayonda) |

Yakka o'yin (Editor play mode, headless): o'yinchi paydo bo'lishi, 5 zombi to'lqini, zombini o'ldirish va hisoblash, yiqilish/tiriltirish – o'tdi.

## Qo'lda sinalishi kerak (hali tekshirilmagan)
Haqiqiy ikki kompyuter (Wi-Fi), vizual sifat/his, qurol va bolta bilan jang, E bilan buyum olish va tiriltirishni ikki o'yinchi bilan, Client chiqib ketishi, Host chiqib ketishi, g'alaba/mag'lubiyat ekranlari, 5 to'lqinni to'liq o'tish. Natijalarni sinab ko'rgach shu yerga yozing.
