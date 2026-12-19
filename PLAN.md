# ZOMBIE SURVIVAL — Final Project Ish Rejasi

Asos: `Final_Project_Multiplayer_Unity_UZ.docx` (talablar, 50 ball) + `Zombie_Survival_Unity6_Qollanma.pdf` (o'yin dizayni).
Variant: **C (o'z g'oyam)** — Co-op First-Person Zombie Survival, 2–3 o'yinchi, Host–Client, LAN/Wi-Fi.

## 0. Boshlashdan oldin hal qilish kerak (xavf)

| # | Masala | Nima qilish |
|---|--------|-------------|
| 1 | Variant C **o'qituvchi tomonidan oldindan tasdiqlanishi shart** | Ish boshlashdan oldin g'oyani (PDF'ning 1–4 bo'limlari) ko'rsating, tasdiq oling |
| 2 | Loyiha Unity **6000.7.0f1**, hujjat **6000.0.10f1** tavsiya qiladi | O'qituvchidan so'rang; muammo bo'lsa 6000.0.x ga ko'chiring (hozir loyiha bo'sh, osonroq) |
| 3 | PDF: NGO + Unity Transport; Docx qo'llanmalari: oddiy C# TCP. Ikkalasi ham mumkin | **NGO** tanlaymiz (PDF shunday; himoyada "NetworkVariable / RPC / Host authority" tushuntirish oson) |
| 4 | Hozir loyihada faqat URP shablon + Input System bor | NGO, Transport, AI Navigation, Cinemachine, TMP hali o'rnatilmagan |
| 5 | PDF'dagi rasmlar — AI konsept-art, o'yin skrinshoti emas | Taqdimotda **faqat Unity'dan olingan haqiqiy skrinshot/video** ishlatamiz |

## 1. Real ko'rinish uchun yondashuv

"Real" = o'yin jonli ishlaydi va 2–3 oynada ko'rinadi, vizual jihatdan bir uslubda. Foto-realizm kerak emas — **bir xil uslub** (hammasi low-poly YOKI hammasi realistik) va yaxshi yoritish (qorong'u shahar, tuman, flashlight) ko'p narsani hal qiladi.

**Vizual uslub qarori: Low-poly / stylized.** Sabab: bepul assetlar ko'p, uslub aralashmaydi, kompyuter yengil, 3 ta oyna ochganda ham tez ishlaydi.

Unity ichida qiladigan vizual ishlar (tashqi dastursiz):
- URP: Post-processing (Vignette, Color Adjustments, Film Grain, Bloom), fog, qorong'u skybox
- Flashlight (Spot Light + shadow), generator chirog'i (emissive material)
- ParticleSystem: yomg'ir, qon/zarba effekti, tutun, uchqun
- UI: HUD, menyu, ikonkalar — Unity UI (uGUI) + TextMeshPro; ikonkalarni o'zimiz sprite sifatida chizamiz yoki bepul to'plamdan olamiz
- Skrinshot/video: Unity Recorder yoki Game view'dan; taqdimot va README uchun

## 2. Tashqaridan olinadigan assetlar (bepul, litsenziyasi toza)

Har bir asset `Assets/ASSETS_CREDITS.md` ga yoziladi (nomi, manba, litsenziya) — hujjatlarda ball uchun foydali.

| Kerak | Manba | Izoh |
|-------|-------|------|
| Qahramon modellari + animatsiya | **Mixamo** (Adobe akkaunt bilan bepul) | Humanoid rig, Idle/Walk/Run/Death/Revive animatsiyalari |
| Zombi modellari | Mixamo (Zombie, Pumpkinhulk va h.k.) yoki Quaternius / Synty bepul paketlar | 3 tur: Walker, Runner, Tank (turli o'lcham/rang) |
| Past-poli shahar, binolar, mashina, devor | **Kenney.nl**, **Quaternius** (CC0) | Tayyor modullar: "City Kit", "Post-Apocalypse" |
| Qurollar | Kenney "Blaster Kit", Quaternius "Guns" | First-person qo'lda ko'rinadigan to'pponcha/miltiq + **bolta** (yaqin jang) |
| Item modellari (batareya, medkit, metall) | Kenney / Quaternius / Unity Asset Store (Free) | Kichik prop'lar |
| Tekstura va HDRI skybox | **Poly Haven**, **ambientCG** (CC0) | Yo'l, beton, zang; kechqurun osmon |
| Ovoz effektlari (qadam, o'q, zombi, generator) | **Freesound.org**, **Pixabay**, Kenney Audio | Litsenziyani tekshiring (CC0 / CC-BY) |
| Fon musiqa | Pixabay Music, Incompetech (CC-BY) | Atmosfera + jang uchun 2 ta |
| Shrift | Google Fonts (OFL) | HUD va menyu |

Eslatma: asset qo'shilganda modelni Humanoid rig'ga sozlash, material'larni URP/Lit ga aylantirish (Edit → Rendering → Materials → Convert) kerak bo'ladi.

## 3. Ball bo'yicha maqsad (50 ball)

| Qism | Ball | Biz nima qilamiz |
|------|------|------------------|
| Multiplayer (lobbi, sinxron, barqarorlik) | 12 | NGO Host/Client, IP bilan ulanish, Ready, disconnect'ni to'g'ri boshqarish, xato xabari |
| O'yin jarayoni | 8 | FPS harakat, zombi AI, pickup, 5 wave, victory/defeat + restart |
| O'z hissa (≥2 original) | 4 | **Team Revival** + **Generator Repair** (to'liq ishlaydigan); vaqt qolsa Scoreboard, Dynamic Weather |
| Interfeys | 3 | Main Menu, Lobby, HUD, Pause, Result |
| Kod sifati | 3 | Papkalar, nomlar, izohlar, konsolda xatosiz |
| Taqdimot | 8 | 8–10 slayd, haqiqiy skrinshot, tarmoq sxemasi |
| Himoya | 7 | 2–3 oynada jonli demo; Host/Client/NetworkVariable/RPC savollari |
| Hujjat | 5 | README, 1–2 bet hisobot, Library/Temp/Logs'siz arxiv |

## 4. Bosqichma-bosqich reja

Har bosqich oxirida: kichik test + loyiha nusxasi/Git commit. **Multiplayer'ni oxirigacha qoldirmaymiz** — 4-bosqichda ishlashi shart.

| # | Bosqich | Ishlar | Tayyor deb hisoblanadi |
|---|---------|--------|------------------------|
| 1 | Setup | Paketlar (NGO, Transport, AI Navigation, Cinemachine, TMP), Input System, papka tuzilmasi, Git, `.gitignore`, 3 sahna (MainMenu, Lobby, SurvivalMap) | Loyiha xatosiz ochiladi |
| 2 | Environment | Kenney/Quaternius bilan kichik xarita: boshpana, yo'llar, to'siqlar, generator joyi; yoritish, fog, skybox; NavMesh bake | Xaritada yurish mumkin, NavMesh bor |
| 3 | Player (yakka) | FPS controller, kamera, sprint+stamina, health, HUD, o'qotar qurol (hitscan) + **bolta** (yaqin jang, sichqoncha 2-tugma) | Yakka o'yinchi to'liq boshqariladi |
| 4 | Multiplayer | NetworkManager+UnityTransport, Player prefab (NetworkObject, NetworkTransform, owner-only kamera/input), Host/Join UI (IP:port), Lobby + Ready, disconnect | **2 ta oynada bir-birini ko'radi** |
| 5 | Zombie AI | NavMeshAgent, Animator, holatlar (Idle/Chase/Attack/Dead), server-authoritative, 3 tur | Zombi hamma klientda bir xil |
| 6 | Wave System | 5 to'lqin (5/8/12/16/20), spawn nuqtalari, taymer, wave UI, `NetworkVariable` | To'lqinlar to'g'ri almashadi |
| 7 | Inventory/Pickup | Medkit, Battery, Metal, Food, Keycard; server tasdiqlaydi, bir marta olinadi | Pickup faqat 1 marta hisoblanadi |
| 8 | Custom features | **Generator Repair** (batareya+metall → generator → missiya), **Team Revival** (yiqilgan o'yinchini ushlab turib tiriltirish) | Ikkalasi ham 2–3 oynada ishlaydi |
| 9 | UI & Polish | Main Menu, Pause, Victory/Defeat, Restart, audio, particle, post-processing | O'yin yakunlangan ko'rinadi |
| 10 | Test & Build | 2–3 oyna/qurilma testi, xatolarni tuzatish, Windows/Linux build, jadvalga natija yozish | Barqaror build |
| 11 | Topshirish | README, hisobot, slaydlar, 1–2 daqiqalik video, arxiv, nutq mashqi | Himoyaga tayyor |

## 5. Texnik qarorlar (qisqa)

- **Authority:** Host = server. Zombi AI, wave, health, pickup, victory/defeat — faqat Host hisoblaydi. Klient faqat input yuboradi.
- **Sinxron:** `NetworkTransform` (o'yinchi/zombi), `NetworkVariable` (health, wave, resurs, game state), `ServerRpc/ClientRpc` (otish, pickup, revive so'rovi).
- **Barqarorlik:** `OnClientDisconnectCallback`, ulanish timeout'da xato matni, host chiqsa — sessiya yopilib menyuga qaytish.
- **Tarmoq:** bir xil Wi-Fi/LAN, IP + port (default 7777). Firewall'da portni ochishni README'ga yozamiz.
- **Kamera:** har bir o'yinchida faqat `IsOwner` bo'lganning kamerasi/inputi yoqiladi.

## 6. Papka tuzilmasi

```
Assets/
  Art/ (Characters, Zombies, Environment, Materials, Textures)
  Audio/ (Music, Ambient, SFX)
  Prefabs/ (Players, Zombies, Items, Network)
  Scenes/ (MainMenu, Lobby, SurvivalMap)
  Scripts/ (Core, Player, Network, ZombieAI, WaveSystem, Inventory, Objectives, UI, Audio)
  UI/ (MainMenu, Lobby, HUD, Results)
  ASSETS_CREDITS.md
README.md
```

## 7. Asosiy skriptlar

GameManager · NetworkManagerController · LobbyManager · PlayerController · PlayerHealth · ZombieAI · ZombieSpawner · WaveManager · InventoryManager · ItemPickup · GeneratorSystem · RevivalSystem · ScoreManager · UIManager · AudioManager

## 8. Test jadvali (natijani faqat haqiqatan sinagandan keyin yozamiz)

| № | Sinov | Natija |
|---|-------|--------|
| 1 | Host sessiya ochadi → lobbi | ☐ |
| 2 | Client IP orqali ulanadi | ☐ |
| 3 | Uchinchi o'yinchi ulanadi | ☐ |
| 4 | Harakat barchada sinxron | ☐ |
| 5 | Zombi spawn hammada ko'rinadi | ☐ |
| 6 | Pickup bir marta hisoblanadi | ☐ |
| 7 | Wave tugab keyingisi boshlanadi | ☐ |
| 8 | Client chiqib ketadi — sessiya buzilmaydi | ☐ |
| 9 | Host chiqadi — xabar chiqadi, menyuga qaytadi | ☐ |
| 10 | Victory/Defeat hammada bir xil | ☐ |
| 11 | Revival ishlaydi | ☐ |
| 12 | Generator Repair ishlaydi | ☐ |
| 13 | Noto'g'ri IP — xato xabari | ☐ |

## 9. Taqdimot (8–10 slayd, 5–7 daqiqa)

1 Sarlavha (variant C) · 2 G'oya va janr · 3 Skrinshotlar (haqiqiy) · 4 Host–Client sxemasi · 5 Ulanish jarayoni · 6 Mening imkoniyatlarim (Revival, Generator) · 7 Qiyinchiliklar (2–3 haqiqiy xato) · 8 Test natijalari · 9 Xulosa · 10 Savollar.
Slaydda matn kam, skrinshot ko'p. Nutq o'z so'zlar bilan.

## 10. Himoyaga tayyorgarlik

Javob bera olish kerak: Host nima qiladi/Client nima qiladi · nima sinxronlanadi · `NetworkVariable` vs RPC farqi · nega Host authority · Revival va Generator kodini ochib tushuntirish · NavMesh AI qanday ishlaydi.

## 11. Topshirish

`ZombieSurvival_Project.zip` (Library/Temp/Logs'siz) yoki GitHub · `Build/` · taqdimot (pptx/PDF) · `README.md` · `Project_Report.pdf` (1–2 bet) · `Gameplay_Demo.mp4` (ixtiyoriy, tavsiya).

## 12. Vaqt taqsimoti (taxminiy)

Setup+Environment 15% · Player+Multiplayer 30% · Zombie+Wave+Pickup 25% · Custom features 10% · UI/Polish 10% · Test+Hujjat+Taqdimot 10%.
Qisqartirish kerak bo'lsa tashlab yuboriladi: Dynamic Weather → Scoreboard → Keycard/Food → 3-zombi turi. **Tashlanmaydi:** multiplayer, 2 original imkoniyat, victory/defeat.
