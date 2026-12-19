# Zombie Survival

3D hamkorlikdagi (co-op) omon qolish o'yini, **1–3 o'yinchi**, Host–Client, bir xil Wi-Fi/LAN tarmog'ida.
Variant C (o'z g'oyam). Unity 6 (URP), Netcode for GameObjects.

**Maqsad:** generatorni tuzat (3 batareya + 4 metall), kalit-kartani top, 5 ta zombi to'lqinidan omon qol va vertolyot maydoniga birga yet.

## Talablar
- Unity **6000.7.0f1** (Unity Hub orqali). Paketlar (NGO 3.3.1, AI Navigation, Cinemachine, Recorder, Input System) birinchi ochilishda internetdan yuklanadi.

## Ishga tushirish (Editor)
1. Loyihani Unity Hub'da oching, paketlar yuklanishini kuting (Console'da xato bo'lmasligi kerak).
2. `Assets/Scenes/MainMenu` sahnasini oching va **Play** bosing. (O'yin har doim MainMenu'dan boshlanadi.)
3. Agar sahna/prefablar buzilgan bo'lsa: menyu **Zombie Survival → Build Everything** hammasini qayta quradi, **Zombie Survival → Verify Build** tekshiradi.

## Yakka o'yin
MainMenu → **New Game (solo)**.

## Multiplayer (Host + Client)
**Host (xona ochuvchi):** MainMenu → Multiplayer → **Create Room (Host)**. Lobbida ekranning tepasida ko'rsatilgan manzilni (masalan `192.168.1.5:7777`) do'stlarga ayting.
**Client:** MainMenu → Multiplayer → IP maydoniga Host manzilini yozing → **Join Room**. Lobbida qahramonni tanlang va **Ready** bosing.
**Host:** hamma tayyor bo'lgach **START GAME**.

Bir kompyuterda sinash: Editor + Build (yoki ikki Build) oching; Client IP: `127.0.0.1`.
Port: **7777 (UDP)**. Boshqa kompyuterdan ulanilmasa, Host kompyuterida firewall'da shu portni oching.
Xonaga maksimum 3 o'yinchi qo'shiladi; o'yin boshlangach yangi o'yinchi qabul qilinmaydi.

## Boshqaruv
| Tugma | Vazifa |
|---|---|
| W A S D / Mouse | Yurish / kamera |
| Shift / Space | Yugurish (stamina) / sakrash |
| Chap tugma / O'ng tugma | O'qotar qurol / Bolta |
| R | Qayta o'qlash |
| H | Medkit ishlatish |
| E | Buyum olish, generatorni tuzatish, **yiqilgan jamoadoshni tiriltirish (ushlab turing)** |
| F | Fonar |
| Tab (ushlab turish) | Jamoa hisob jadvali |
| M | Minixarita |
| Esc | Pauza (sozlamalar, jamoa holati, menyuga qaytish) |

## O'yin qoidalari
- **To'lqinlar:** 5 ta (5/8/12/16/20 zombi). Turlari: Walker, Runner (3-to'lqindan), Tank (4-to'lqindan). O'yinchi soni 3 bo'lsa zombi 25% ko'proq.
- **Resurslar:** batareya va metall jamoaviy; medkit va o'q-dori shaxsiy; kalit-karta jamoaviy.
- **Yutish:** generator ishlaydi + kalit-karta topilgan + 5 to'lqin tugagan → vertolyot maydoniga kamida bitta tirik o'yinchi yetadi.
- **Yutqazish:** hamma o'yinchi yiqilgan/halok yoki 15 daqiqalik missiya vaqti tugadi.

## O'zim qo'shgan imkoniyatlar (qo'llanmadan tashqari)
1. **Team Revival System** – [RevivalSystem.cs](Assets/Scripts/Player/RevivalSystem.cs): yiqilgan o'yinchi 35 soniya ichida jamoadosh tomonidan E ni ushlab turib tiriltiriladi; ikki kishi tezroq tiriltiradi.
2. **Generator Repair System** – [GeneratorSystem.cs](Assets/Scripts/Objectives/GeneratorSystem.cs): jamoaviy resurs yig'ish va missiya maqsadi.
3. **Team Scoreboard** – Tab: o'ldirish, tiriltirish, buyum, tuzatish statistikasi ([PlayerStats.cs](Assets/Scripts/Player/PlayerStats.cs), [ScoreManager.cs](Assets/Scripts/Objectives/ScoreManager.cs)).
4. **Dynamic Weather** – [WeatherSystem.cs](Assets/Scripts/Core/WeatherSystem.cs): to'lqinlar oshgan sayin tuman quyuqlashadi, 3-to'lqindan yomg'ir boshlanadi.
5. Bolta (yaqin jang), headshot (2x zarar), minixarita, kod orqali yaratilgan ovozlar.

## Tarmoq arxitekturasi (himoya uchun)
- **Host = server** (autoritet): zombi AI, to'lqinlar, zarar, o'q-dori, buyum olish, g'alaba/mag'lubiyat.
- **Client** faqat so'rov yuboradi (`[Rpc(SendTo.Server)]`: otish, olish, tiriltirish, tayyorlik) va server tasdiqlagan holatni ko'radi.
- **NetworkVariable**: salomatlik, yiqilish, o'q-dori, to'lqin, jamoa resurslari, o'yin holati.
- **NetworkTransform**: o'yinchi (owner-authoritative), zombi (server-authoritative).
- **Buyum bir marta olinadi:** `ItemPickup.Taken` serverda tekshiriladi, keyin `Despawn`.
- **Barqarorlik:** ConnectionApproval (xona to'la / o'yin boshlangan), noto'g'ri IP'da 10 soniyadan keyin xato xabari, Host chiqsa Client menyuga qaytadi, Client chiqsa o'yin davom etadi.

## Loyiha tuzilmasi
`Assets/Scripts/{Core,Player,Network,ZombieAI,WaveSystem,Inventory,Objectives,UI,Audio}`, `Assets/Editor/GameBuilder.cs` (sahna/prefab quruvchi), `Assets/Prefabs`, `Assets/Scenes`.

## Asset eslatmasi
Hozirgi versiyada hamma narsa Unity primitivlaridan quriladi va ovozlar kod bilan yaratiladi (tashqi fayl yo'q). Mixamo/Kenney/Quaternius modellarini qo'shsangiz, [Assets/ASSETS_CREDITS.md](Assets/ASSETS_CREDITS.md) ga yozing.
