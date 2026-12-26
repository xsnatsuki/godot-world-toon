extends Control
## Launcher + updater di dalam game.
##
## Alur:
## 1. Muat .pck hasil unduhan sebelumnya (bila ada) supaya konten terbaru aktif.
## 2. Cek manifest versi dari UpdateConfig.UPDATE_MANIFEST_URL.
## 3. Bila ada versi lebih baru: unduh .pck dengan progress bar,
##    verifikasi hash SHA-256 bila manifest menyediakannya, simpan ke user://,
##    muat dengan ProjectSettings.load_resource_pack().
## 4. Tombol "Main" aktif -> masuk scene utama.
## Bila offline/gagal/URL masih placeholder: tetap bisa main versi lokal.

var _status: Label
var _progress: ProgressBar
var _play_button: Button
var _version_label: Label
var _http: HTTPRequest
var _manifest: Dictionary = {}
var _downloading := false


func _ready() -> void:
	_build_ui()
	# Mode screenshot untuk pengujian: langsung masuk game.
	if "--eva-screenshot" in OS.get_cmdline_user_args():
		_enter_game.call_deferred()
		return
	_load_downloaded_pack()
	_check_for_update()


func _build_ui() -> void:
	var bg := ColorRect.new()
	bg.color = Color(0.45, 0.75, 1.0)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(bg)

	# Bukit dekoratif sederhana di bagian bawah layar.
	var hill := ColorRect.new()
	hill.color = Color(0.35, 0.75, 0.42)
	hill.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
	hill.offset_top = -150
	add_child(hill)
	var hill2 := ColorRect.new()
	hill2.color = Color(0.25, 0.65, 0.36)
	hill2.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
	hill2.offset_top = -90
	add_child(hill2)

	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(center)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 18)
	center.add_child(vbox)

	var title := Label.new()
	title.text = "🌸 World Toon 🌸"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 64)
	title.add_theme_color_override("font_color", Color.WHITE)
	title.add_theme_color_override("font_shadow_color", Color(0.1, 0.3, 0.5, 0.6))
	title.add_theme_constant_override("shadow_offset_x", 3)
	title.add_theme_constant_override("shadow_offset_y", 3)
	vbox.add_child(title)

	var subtitle := Label.new()
	subtitle.text = "Petualangan di padang rumput toon"
	subtitle.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	subtitle.add_theme_font_size_override("font_size", 24)
	subtitle.add_theme_color_override("font_color", Color(1, 1, 1, 0.95))
	vbox.add_child(subtitle)

	_progress = ProgressBar.new()
	_progress.custom_minimum_size = Vector2(520, 28)
	_progress.min_value = 0
	_progress.max_value = 100
	_progress.value = 0
	_progress.show_percentage = true
	vbox.add_child(_progress)

	_status = Label.new()
	_status.text = "Menyiapkan..."
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status.add_theme_font_size_override("font_size", 20)
	_status.add_theme_color_override("font_color", Color.WHITE)
	vbox.add_child(_status)

	_play_button = Button.new()
	_play_button.text = "▶  Main"
	_play_button.custom_minimum_size = Vector2(260, 64)
	_play_button.add_theme_font_size_override("font_size", 32)
	_play_button.disabled = true
	_play_button.pressed.connect(_enter_game)
	var btn_center := CenterContainer.new()
	btn_center.add_child(_play_button)
	vbox.add_child(btn_center)

	_version_label = Label.new()
	_version_label.text = "Versi " + _local_version()
	_version_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_version_label.add_theme_font_size_override("font_size", 16)
	_version_label.add_theme_color_override("font_color", Color(1, 1, 1, 0.85))
	vbox.add_child(_version_label)


func _local_version() -> String:
	if FileAccess.file_exists(UpdateConfig.VERSION_FILE):
		var f := FileAccess.open(UpdateConfig.VERSION_FILE, FileAccess.READ)
		if f:
			var v := f.get_as_text().strip_edges()
			if v != "":
				return v
	return UpdateConfig.BUNDLED_VERSION


func _load_downloaded_pack() -> void:
	if FileAccess.file_exists(UpdateConfig.DOWNLOADED_PCK):
		var ok := ProjectSettings.load_resource_pack(UpdateConfig.DOWNLOADED_PCK)
		if ok:
			print("[launcher] update.pck dimuat, versi ", _local_version())
		else:
			push_warning("[launcher] gagal memuat update.pck, pakai versi bawaan")


func _check_for_update() -> void:
	if not UpdateConfig.is_configured():
		_status.text = "Server update (Google Drive) belum diatur, main versi lokal yaa."
		_progress.value = 100
		_play_button.disabled = false
		return
	_status.text = "Mengecek update..."
	_http = HTTPRequest.new()
	_http.timeout = 20.0
	_http.max_redirects = 8 # Google Drive direct link memakai redirect
	add_child(_http)
	_http.request_completed.connect(_on_manifest_received)
	var err := _http.request(UpdateConfig.manifest_url())
	if err != OK:
		_offline_fallback("Tidak bisa menghubungi Google Drive.")


func _offline_fallback(message: String) -> void:
	_status.text = message + " Main versi lokal."
	_progress.value = 100
	_play_button.disabled = false


func _on_manifest_received(result: int, response_code: int, _headers: PackedStringArray, body: PackedByteArray) -> void:
	if result != HTTPRequest.RESULT_SUCCESS or response_code != 200:
		_offline_fallback("Cek update gagal (offline?).")
		return
	# Jebakan Google Drive: bila file belum dibagikan publik atau kena
	# halaman konfirmasi, yang kembali HTML, bukan JSON.
	var text := body.get_string_from_utf8().strip_edges()
	if text.begins_with("<"):
		_offline_fallback("Manifest di Drive belum bisa diakses publik.")
		return
	var parsed: Variant = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		_offline_fallback("Manifest update tidak valid.")
		return
	_manifest = parsed
	var remote_version := str(_manifest.get("version", ""))
	var pck_url := str(_manifest.get("pck_url", ""))
	if remote_version == "" or pck_url == "":
		_offline_fallback("Manifest update tidak lengkap.")
		return
	if _compare_versions(remote_version, _local_version()) <= 0:
		_status.text = "Sudah versi terbaru (" + _local_version() + ")."
		_progress.value = 100
		_play_button.disabled = false
		return
	_status.text = "Update %s tersedia, mengunduh..." % remote_version
	_download_pack(pck_url)


func _download_pack(pck_url: String) -> void:
	_downloading = true
	_play_button.disabled = true
	var http := HTTPRequest.new()
	http.timeout = 0.0 # unduhan besar, jangan timeout
	http.max_redirects = 8 # Google Drive direct link memakai redirect
	http.download_file = UpdateConfig.DOWNLOADED_PCK + ".tmp"
	add_child(http)
	http.request_completed.connect(_on_pack_downloaded)
	var err := http.request(pck_url)
	if err != OK:
		_downloading = false
		_offline_fallback("Unduhan update gagal dimulai.")
		return
	# Pantau progress selama mengunduh.
	while _downloading and is_instance_valid(http):
		var total := http.get_body_size()
		var got := http.get_downloaded_bytes()
		if total > 0:
			_progress.value = float(got) / float(total) * 100.0
			_status.text = "Mengunduh update... %.1f / %.1f MB" % [got / 1048576.0, total / 1048576.0]
		await get_tree().process_frame


func _on_pack_downloaded(result: int, response_code: int, _headers: PackedStringArray, _body: PackedByteArray) -> void:
	_downloading = false
	var tmp_path := UpdateConfig.DOWNLOADED_PCK + ".tmp"
	if result != HTTPRequest.RESULT_SUCCESS or response_code != 200:
		DirAccess.remove_absolute(tmp_path)
		_offline_fallback("Unduhan update gagal.")
		return
	# Jebakan Google Drive: file besar bisa kena halaman konfirmasi
	# virus-scan, sehingga yang terunduh HTML, bukan .pck.
	# File .pck Godot diawali magic "GDPC"; selain itu anggap gagal.
	var head := FileAccess.open(tmp_path, FileAccess.READ)
	var magic := ""
	if head:
		magic = head.get_buffer(4).get_string_from_ascii()
		head.close()
	if magic != "GDPC":
		DirAccess.remove_absolute(tmp_path)
		_offline_fallback("Unduhan dari Drive terhalang halaman konfirmasi.")
		return
	# Verifikasi hash bila manifest menyediakannya.
	var expected_hash := str(_manifest.get("sha256", "")).to_lower()
	if expected_hash != "":
		var actual := FileAccess.get_sha256(tmp_path).to_lower()
		if actual != expected_hash:
			DirAccess.remove_absolute(tmp_path)
			_offline_fallback("File update rusak (hash tidak cocok).")
			return
	# Ganti pck lama dengan yang baru.
	if FileAccess.file_exists(UpdateConfig.DOWNLOADED_PCK):
		DirAccess.remove_absolute(UpdateConfig.DOWNLOADED_PCK)
	var err := DirAccess.rename_absolute(tmp_path, UpdateConfig.DOWNLOADED_PCK)
	if err != OK:
		_offline_fallback("Gagal menyimpan update.")
		return
	var remote_version := str(_manifest.get("version", UpdateConfig.BUNDLED_VERSION))
	var vf := FileAccess.open(UpdateConfig.VERSION_FILE, FileAccess.WRITE)
	if vf:
		vf.store_string(remote_version)
		vf.close()
	_load_downloaded_pack()
	_version_label.text = "Versi " + remote_version
	_status.text = "Update ke versi %s selesai!" % remote_version
	_progress.value = 100
	_play_button.disabled = false


func _compare_versions(a: String, b: String) -> int:
	# Bandingkan "1.2.3" secara numerik per bagian. >0 bila a lebih baru.
	var pa := a.split(".")
	var pb := b.split(".")
	for i in maxi(pa.size(), pb.size()):
		var na := int(pa[i]) if i < pa.size() else 0
		var nb := int(pb[i]) if i < pb.size() else 0
		if na != nb:
			return 1 if na > nb else -1
	return 0


func _enter_game() -> void:
	get_tree().change_scene_to_file(UpdateConfig.MAIN_SCENE)
