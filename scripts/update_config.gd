class_name UpdateConfig
extends RefCounted

## Konfigurasi sistem update di dalam game — hosting file di GitHub.
##
## Cara kerjanya:
## - Launcher mengecek manifest.json dari repo GitHub (raw URL di bawah).
## - Bila versi di manifest lebih baru, file game.pck diunduh dari
##   GitHub Release, diverifikasi hash SHA-256 + magic "GDPC", lalu
##   dimuat dengan ProjectSettings.load_resource_pack().
## - APK cukup diinstal sekali; update konten berikutnya cukup lewat
##   GitHub, tanpa install ulang aplikasi.
##
## Cara menerbitkan update berikutnya (tanpa install ulang APK):
## 1. Ubah/tambah konten game.
## 2. Ekspor .pck baru: Godot -> Project -> Export -> Android ->
##    Export PCK/ZIP, atau headless:
##    godot --headless --path . --export-pack "Android" game.pck
## 3. Buat GitHub Release baru di repo ini, tag misalnya update-v1.0.2,
##    unggah game.pck sebagai aset release.
## 4. Perbarui update/manifest.json di repo: naikkan "version", ganti
##    "pck_url" ke URL aset release baru, sesuaikan "size" dan "sha256"
##    (hitung dengan: sha256sum game.pck), lalu commit/push ke main.
## 5. Pemain membuka game -> update terunduh otomatis. Selesai.
##
## Isi manifest.json contoh:
## {
##   "version": "1.0.2",
##   "pck_url": "https://github.com/xsnatsuki/godot-world-toon/releases/download/update-v1.0.2/game.pck",
##   "size": 123456,
##   "sha256": "hash_sha256_file_pck_dalam_hex"
## }

# URL manifest update di GitHub (branch main, folder update/).
const UPDATE_MANIFEST_URL := "https://raw.githubusercontent.com/xsnatsuki/godot-world-toon/main/update/manifest.json"

# Versi konten yang ikut terbawa di dalam APK awal.
const BUNDLED_VERSION := "1.0.0"

# File penyimpanan versi + pck hasil unduhan di user://
const VERSION_FILE := "user://version.txt"
const DOWNLOADED_PCK := "user://update.pck"

# Scene utama game setelah launcher selesai.
const MAIN_SCENE := "res://main.tscn"


static func manifest_url() -> String:
	return UPDATE_MANIFEST_URL


static func is_configured() -> bool:
	return UPDATE_MANIFEST_URL.begins_with("https://")
