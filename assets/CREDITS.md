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

- `leviathan/` — mesh OBJ statis karakter Leviathan (body01, clothes01,
  hair, face, eyes) + senjata jangkar (weapon01) dan tekstur albedo PNG-nya,
  diambil dari paket Drive milik Natsuki. Kereta/gerbong/rel dari paket yang
  sama **tidak dipakai** atas permintaan Natsuki.
- Catatan jujur: mesh ini **tanpa rig/bone weights**. Rig + animasi aslinya
  ada di bundle Unity mentah di paket Drive dan belum terkonversi ke Godot,
  jadi di game Leviathan dianimasikan prosedural (bob, miring, squash,
  napas, jangkar bergoyang).

## Poly Haven (CC0 1.0) — sisa dari v1.1.0

- `models/food_apple_01` — apel pungutan.
- `models/wine_barrel_01` — tong anggur (fisika).

Aset Poly Haven lain dari v1.1.0 (HDRI, tekstur PBR realistis, boulder,
tunggul, rumput, peti lama) sudah dibuang di v1.2.0 karena tema berganti
ke stylized MegaKit.
