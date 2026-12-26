# Kredit Aset

## MegaKit — Quaternius (CC0 1.0, domain publik)

- `megakit/nature/` — subset **Stylized Nature MegaKit** (versi Standard):
  pohon CommonTree/Pine/TwistedTree/DeadTree, bush, grass, flower, fern,
  clover, plant, mushroom, rock, pebble, batu pijakan RockPath.
- `megakit/village/` — subset **Medieval Village MegaKit** (versi Standard):
  potongan rumah modular (dinding plaster & bata tidak rata, pintu, atap
  genteng bundar, lantai kayu, tiang sudut), pagar kayu, gerobak (wagon),
  peti (crate), cerobong (chimney), tanaman rambat (vine).

Tekstur MegaKit diturunkan ke maks 512px supaya ukuran game ringan di Android.

## Leviathan — aset milik Natsuki (dari Google Drive pribadi)

- `leviathan/leviathan.glb` — mesh Leviathan (body01, clothes01, hair,
  face, eyes) dari paket Drive milik Natsuki, di-skin ulang ke skeleton
  Universal Animation Library. Senjata jangkar `weapon01` tetap mesh OBJ.
  Kereta/gerbong/rel dari paket yang sama **tidak dipakai** atas permintaan
  Natsuki.
- Catatan jujur: rig + animasi asli Leviathan ada di bundle Unity mentah
  (`.ys`) yang terenkripsi (Unity CN AssetBundle encryption, tanpa kunci
  di paket), jadi belum bisa dikonversi langsung. Animasi lari + lompat
  yang dipakai berasal dari Universal Animation Library di Drive Natsuki
  (lihat di bawah); hanya run + jump yang dipakai, sisanya logic + fisika.

## Universal Animation Library — Quaternius (CC0 1.0)

- Skeleton + animasi `Sprint_Loop` (run), `Jump_Start`, `Jump_Loop`,
  `Jump_Land` dari **Universal Animation Library** (versi Standard,
  format glTF Unreal-Godot root-motion), diambil dari Google Drive
  Natsuki. Root motion run: 5,5 m per siklus 0,667 detik (8,25 m/detik);
  `speed_scale` animasi diselaraskan dengan kecepatan nyata karakter
  supaya langkah cocok dengan jarak tempuh di world.

## Poly Haven (CC0 1.0) — sisa dari v1.1.0

- `models/food_apple_01` — apel pungutan.
- `models/wine_barrel_01` — tong anggur (fisika).

Aset Poly Haven lain dari v1.1.0 (HDRI, tekstur PBR realistis, boulder,
tunggul, rumput, peti lama) sudah dibuang di v1.2.0 karena tema berganti
ke stylized MegaKit.
