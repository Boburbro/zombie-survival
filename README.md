# Zombie Survival

3D hamkorlikdagi (co-op) omon qolish o'yini, **1–3 o'yinchi**, Host–Client, bir xil Wi-Fi/LAN tarmog'ida.
Variant C (o'z g'oyam). Unity 6 (URP), Netcode for GameObjects.

**Maqsad:** generatorni tuzat (3 batareya + 4 metall), kalit-kartani top, 5 ta zombi to'lqinidan omon qol va vertolyot maydoniga birga yet.

## Talablar
- Unity **6000.7.0f1** (Unity Hub orqali). Paketlar (NGO 3.3.1, AI Navigation, Cinemachine, Recorder, Input System) birinchi ochilishda internetdan yuklanadi.
- **Git LFS**: katta modellar shu orqali saqlanadi. Klonlashdan oldin bir marta `git lfs install` ni bajaring.

## Ishga tushirish (Editor)
1. Loyihani Unity Hub'da oching, paketlar yuklanishini kuting (Console'da xato bo'lmasligi kerak).
2. `Assets/Scenes/MainMenu` sahnasini oching va **Play** bosing. (O'yin har doim MainMenu'dan boshlanadi.)
3. Agar sahna/prefablar buzilgan bo'lsa: menyu **Zombie Survival → Build Everything** hammasini qayta quradi, **Zombie Survival → Verify Build** tekshiradi.

## Yakka o'yin
Bosh menyu → **Play solo**. O'yin interfeysi to'liq inglizcha.

O'yin boshida **How to survive** ekrani chiqadi: nimani qayerdan topish va keyin nima qilish xaritada raqamlar bilan ko'rsatilgan. Uni keyin ham Esc → **How to survive** orqali ochsa bo'ladi. Hamma o'yinchi ekranni yopguncha (ko'pi bilan 60 soniya) taymer turadi.

## Multiplayer (Host + Client)
**Host (xona ochuvchi):** Bosh menyu → **Play with friends** → **Create room**. Lobbida o'ng yuqorida turgan manzilni (masalan `192.168.1.5`) do'stlarga ayting.
**Client:** Bosh menyu → **Play with friends** → manzilni yozing → **Join**. Lobbida qahramonni tanlang va **I'm ready** tugmasini bosing.
**Host:** hamma tayyor bo'lgach **Start game**.

Bir kompyuterda sinash: Editor + Build (yoki ikki Build) oching; Client IP: `127.0.0.1`.
Port: **7777 (UDP)**. Boshqa kompyuterdan ulanilmasa, Host kompyuterida firewall'da shu portni oching.
Xonaga maksimum 3 o'yinchi qo'shiladi; o'yin boshlangach yangi o'yinchi qabul qilinmaydi.

## Brauzer versiyasi (faqat yakka o'yin)
Yig'ish: Unity menyusi **Zombie Survival → Build Web**. Natija `Build/Web` papkasida. Fayl ustiga ikki marta bosib ochilmaydi, veb-server kerak:

```bash
python3 -m http.server 8123 --directory Build/Web
```

Keyin brauzerda `http://localhost:8123` ni oching. Brauzer server ocholmaydi va UDP ishlatolmaydi, shuning uchun u yerda multiplayer yo'q: do'stlar bilan o'ynash uchun kompyuter versiyasi kerak.

## Boshqaruv
| Tugma | Vazifa |
|---|---|
| W A S D / Mouse | Yurish / kamera |
| Shift / Space | Yugurish (stamina) / sakrash |
| Chap tugma | Hujum (1 = miltiq, 2 = lom, Q yoki g'ildirak = almashtirish) |
| R | Qayta o'qlash |
| H | Medkit ishlatish |
| E | Buyum olish, generatorni tuzatish, **yiqilgan jamoadoshni tiriltirish (ushlab turing)** |
| F | Fonar |
| Tab (ushlab turish) | Jamoa hisob jadvali |
| M | Katta xaritani ochish / yopish |
| Esc | Pauza (jamoa, sozlamalar, tugmalar, menyuga qaytish); ochiq bo'limdan bir qadam orqaga |

## O'yin qoidalari
- **To'lqinlar:** 5 ta (5/8/12/16/20 zombi). Turlari: Walker, Runner (3-to'lqindan), Tank (4-to'lqindan). O'yinchi soni 3 bo'lsa zombi 25% ko'proq.
- **Hududlar:** batareyalar uylar hovlisida (shimoli-g'arb va janubi-sharq), metall ko'chalarda, kalit-karta eski qabristonda (janubi-g'arb), generator boshpanada, vertolyot maydoni shimoli-sharqda.
- **Resurslar:** batareya va metall jamoaviy; medkit va o'q-dori shaxsiy; kalit-karta jamoaviy.
- **Yutish:** generator ishlaydi + kalit-karta topilgan + 5 to'lqin tugagan → vertolyot maydoniga kamida bitta tirik o'yinchi yetadi.
- **Yiqilish:** sog'liq tugasa, tik turgan sherik bo'lsa o'yinchi yiqiladi va uni 35 soniya ichida tiriltirsa bo'ladi. Yakka o'yinda darhol halok bo'ladi.
- **Yutqazish:** hamma o'yinchi yiqilgan/halok yoki 15 daqiqalik missiya vaqti tugadi.

## O'zim qo'shgan imkoniyatlar (qo'llanmadan tashqari)
1. **Team Revival System** – [RevivalSystem.cs](Assets/Scripts/Player/RevivalSystem.cs): yiqilgan o'yinchi 35 soniya ichida jamoadosh tomonidan E ni ushlab turib tiriltiriladi; ikki kishi tezroq tiriltiradi.
2. **Generator Repair System** – [GeneratorSystem.cs](Assets/Scripts/Objectives/GeneratorSystem.cs): jamoaviy resurs yig'ish va missiya maqsadi.
3. **Team Scoreboard** – Tab: o'ldirish, tiriltirish, buyum, tuzatish statistikasi ([PlayerStats.cs](Assets/Scripts/Player/PlayerStats.cs), [ScoreManager.cs](Assets/Scripts/Objectives/ScoreManager.cs)).
4. **Dynamic Weather** – [WeatherSystem.cs](Assets/Scripts/Core/WeatherSystem.cs): to'lqinlar oshgan sayin tuman quyuqlashadi, 3-to'lqindan yomg'ir boshlanadi.
5. Lom (yaqin jang), headshot (2x zarar), kichik va katta xarita, topshiriq ekrani, 4 ta qahramon.

## Tarmoq arxitekturasi (himoya uchun)
- **Host = server** (autoritet): zombi AI, to'lqinlar, zarar, o'q-dori, buyum olish, g'alaba/mag'lubiyat.
- **Client** faqat so'rov yuboradi (`[Rpc(SendTo.Server)]`: otish, olish, tiriltirish, tayyorlik) va server tasdiqlagan holatni ko'radi.
- **NetworkVariable**: salomatlik, yiqilish, o'q-dori, to'lqin, jamoa resurslari, o'yin holati.
- **NetworkTransform**: o'yinchi (owner-authoritative), zombi (server-authoritative).
- **Buyum bir marta olinadi:** `ItemPickup.Taken` serverda tekshiriladi, keyin `Despawn`.
- **Barqarorlik:** ConnectionApproval (xona to'la / o'yin boshlangan), noto'g'ri IP'da 10 soniyadan keyin xato xabari, Host chiqsa Client menyuga qaytadi, Client chiqsa o'yin davom etadi.

## Loyiha tuzilmasi
`Assets/Scripts/{Core,Player,Network,ZombieAI,WaveSystem,Inventory,Objectives,UI,Audio}`, `Assets/Editor/GameBuilder.cs` (sahna/prefab quruvchi), `Assets/Prefabs`, `Assets/Scenes`.

## Menyu musiqasi
Musiqa faylini (mp3, ogg yoki wav) `Assets/Resources/Music` papkasiga qo'ying va o'yinni qayta yig'ing: bosh menyu va lobbida o'zi chalinadi. Papkada bitta fayl tursin. Manbasi va litsenziyasini `ASSETS_CREDITS.md` ga yozing.

## Asset eslatmasi
Tashqi modellar, teksturalar, ovozlar va shrift manbalari hamda litsenziyalari: [Assets/ASSETS_CREDITS.md](Assets/ASSETS_CREDITS.md). Yangi asset qo'shsangiz, shu faylga yozing.
