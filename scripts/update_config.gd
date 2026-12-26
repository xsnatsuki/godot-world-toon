class_name UpdateConfig
extends RefCounted

## Konfigurasi sistem update di dalam game — hosting file di Google Drive.
##
## Cara menyiapkan (sekali saja, sebelum ekspor APK pertama):
## 1. Unggah dua file ke Google Drive:
##    - manifest.json  (isi contoh di bawah)
##    - game.pck       (hasil ekspor PCK dari Godot)
## 2. Klik kanan kedua file di Drive -> Bagikan -> ubah akses menjadi
##    "Siapa saja yang memiliki link" (Anyone with the link).
## 3. Salin FILE_ID dari link berbagi. Link Drive bentuknya:
##    https://drive.google.com/file/d/FILE_ID_DI_SINI/view?usp=sharing
##    Bagian FILE_ID_DI_SINI itulah yang disalin.
## 4. Tempel FILE_ID manifest.json ke MANIFEST_FILE_ID di bawah ini.
##    URL .pck tidak perlu diisi di sini — launcher mengambilnya dari
##    dalam manifest.json, jadi update berikutnya cukup ganti isi manifest.
##
## Isi manifest.json contoh:
## {
##   "version": "1.1.0",
##   "pck_url": "https://drive.google.com/uc?export=download&id=FILE_ID_PCK",
##   "size": 12345678,
##   "sha256": "hash_sha256_file_pck_dalam_hex"
## }
##
## Cara menerbitkan update berikutnya (tanpa install ulang APK):
## 1. Ekspor .pck baru dari Godot (Project -> Export -> Export PCK/ZIP).
## 2. Unggah .pck baru ke Drive, set berbagi "siapa saja yang memiliki link",
##    salin FILE_ID barunya.
## 3. Perbarui manifest.json: naikkan "version", ganti id di "pck_url",
##    sesuaikan "size" dan "sha256". Unggah ulang manifest.json ke Drive
##    (pakai "Kelola versi" / Manage versions agar FILE_ID manifest tetap sama,
##    atau ganti MANIFEST_FILE_ID di config lalu ekspor APK baru — jadi
##    lebih baik pakai Manage versions).
## 4. Pemain membuka game -> update terunduh otomatis.
##
## Selama MANIFEST_FILE_ID masih placeholder, launcher melewati cek update
## dan game versi lokal tetap bisa dimainkan.

# <<< GANTI INI dengan FILE_ID manifest.json dari Google Drive kamu >>>
const MANIFEST_FILE_ID := "GANTI_DENGAN_FILE_ID_MANIFEST_DARI_GOOGLE_DRIVE"

# Template direct download link Google Drive.
const DRIVE_DOWNLOAD_URL := "https://drive.google.com/uc?export=download&id=%s"

# Versi konten yang ikut terbawa di dalam APK/PCK awal.
const BUNDLED_VERSION := "1.0.0"

# File penyimpanan versi + pck hasil unduhan di user://
const VERSION_FILE := "user://version.txt"
const DOWNLOADED_PCK := "user://update.pck"

# Scene utama game setelah launcher selesai.
const MAIN_SCENE := "res://main.tscn"


static func manifest_url() -> String:
	return DRIVE_DOWNLOAD_URL % MANIFEST_FILE_ID


static func is_configured() -> bool:
	return not MANIFEST_FILE_ID.begins_with("GANTI_DENGAN") and MANIFEST_FILE_ID.length() > 10
