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
var _tips_label: Label
var _tip_index := 0
const TIPS := [
	"Tips: dorong peti dan tong, semuanya benda fisika beneran!",
	"Tips: tekan E dekat apel atau kristal untuk memungutnya.",
	"Tips: berenang di kolam bikin jalan lebih lambat.",
	"Tips: scroll atau cubit layar buat zoom kamera ala Genshin.",
	"Tips: desa medieval di depan punya cerobong berasap.",
	"Tips: lari pakai Shift, tapi stamina bisa habis.",
	"Tips: update game terunduh otomatis dari GitHub, tanpa install ulang.",
]


func _ready() -> void:
	_build_ui()
	# Mode screenshot untuk pengujian: langsung masuk game.
	if "--eva-loading-shot" in OS.get_cmdline_user_args():
		_loading_shot()
		return
	if "--eva-screenshot" in OS.get_cmdline_user_args():
		_enter_game.call_deferred()
		return
	_load_downloaded_pack()
	_check_for_update()


func _build_ui() -> void:
	# Latar loading screen: screenshot world MegaKit + cerah tipis.
	var bg := TextureRect.new()
	if ResourceLoader.exists("res://screenshot.png"):
		bg.texture = load("res://screenshot.png")
	bg.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	bg.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(bg)
	var shade := ColorRect.new()
	shade.color = Color(0.04, 0.04, 0.06, 0.45) # gelap tegas ala ZZZ
	shade.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(shade)

	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(center)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 18)
	center.add_child(vbox)

	var title := Label.new()
	title.text = "WORLD MEGAKIT"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 64)
	title.add_theme_color_override("font_color", Color(0.98, 0.85, 0.10)) # lemon-kuning ZZZ
	title.add_theme_color_override("font_shadow_color", Color(0.02, 0.02, 0.03, 0.95))
	title.add_theme_constant_override("shadow_offset_x", 3)
	title.add_theme_constant_override("shadow_offset_y", 3)
	vbox.add_child(title)

	var subtitle := Label.new()
	subtitle.text = "Desa MegaKit bareng Leviathan — gaya ZZZ, kamera Genshin"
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
	var prog_bg := StyleBoxFlat.new()
	prog_bg.bg_color = Color(0.05, 0.05, 0.07, 0.9)
	prog_bg.border_color = Color(0.98, 0.85, 0.10)
	prog_bg.set_border_width_all(2)
	prog_bg.set_corner_radius_all(4)
	var prog_fill := StyleBoxFlat.new()
	prog_fill.bg_color = Color(0.62, 0.92, 0.18) # acid-lime ZZZ
	prog_fill.set_corner_radius_all(4)
	_progress.add_theme_stylebox_override("background", prog_bg)
	_progress.add_theme_stylebox_override("fill", prog_fill)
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
	var btn_style := StyleBoxFlat.new()
	btn_style.bg_color = Color(0.98, 0.85, 0.10)
	btn_style.set_corner_radius_all(4)
	btn_style.border_color = Color(0.04, 0.04, 0.06)
	btn_style.set_border_width_all(3)
	var btn_hover := btn_style.duplicate() as StyleBoxFlat
	btn_hover.bg_color = Color(1.0, 0.92, 0.25)
	var btn_disabled := btn_style.duplicate() as StyleBoxFlat
	btn_disabled.bg_color = Color(0.25, 0.25, 0.28)
	_play_button.add_theme_stylebox_override("normal", btn_style)
	_play_button.add_theme_stylebox_override("hover", btn_hover)
	_play_button.add_theme_stylebox_override("pressed", btn_hover)
	_play_button.add_theme_stylebox_override("disabled", btn_disabled)
	_play_button.add_theme_color_override("font_color", Color(0.05, 0.05, 0.07))
	_play_button.add_theme_color_override("font_disabled_color", Color(1, 1, 1, 0.8))
	_play_button.pressed.connect(_enter_game)
	var btn_center := CenterContainer.new()
	btn_center.add_child(_play_button)
	vbox.add_child(btn_center)

	_tips_label = Label.new()
	_tips_label.text = TIPS[0]
	_tips_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_tips_label.add_theme_font_size_override("font_size", 18)
	_tips_label.add_theme_color_override("font_color", Color(0.98, 0.88, 0.15, 0.95))
	vbox.add_child(_tips_label)
	var tip_timer := Timer.new()
	tip_timer.wait_time = 3.5
	tip_timer.autostart = true
	tip_timer.timeout.connect(func() -> void:
		_tip_index = (_tip_index + 1) % TIPS.size()
		_tips_label.text = TIPS[_tip_index])
	add_child(tip_timer)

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
		_status.text = "Server update belum diatur, main versi lokal yaa."
		_progress.value = 100
		_play_button.disabled = false
		return
	_status.text = "Mengecek update..."
	_http = HTTPRequest.new()
	_http.timeout = 20.0
	_http.max_redirects = 8 # GitHub Release memakai redirect ke CDN
	add_child(_http)
	_http.request_completed.connect(_on_manifest_received)
	var err := _http.request(UpdateConfig.manifest_url())
	if err != OK:
		_offline_fallback("Tidak bisa menghubungi GitHub.")


func _offline_fallback(message: String) -> void:
	_status.text = message + " Main versi lokal."
	_progress.value = 100
	_play_button.disabled = false


func _on_manifest_received(result: int, response_code: int, _headers: PackedStringArray, body: PackedByteArray) -> void:
	if result != HTTPRequest.RESULT_SUCCESS or response_code != 200:
		_offline_fallback("Cek update gagal (offline?).")
		return
	# Bila manifest belum ada / repo tidak bisa diakses, yang kembali
	# bisa berupa HTML/teks error, bukan JSON.
	var text := body.get_string_from_utf8().strip_edges()
	if text.begins_with("<"):
		_offline_fallback("Manifest update di GitHub belum bisa diakses.")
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
	http.max_redirects = 8 # GitHub Release memakai redirect ke CDN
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
	# Pastikan yang terunduh benar-benar .pck, bukan halaman error HTML.
	# File .pck Godot diawali magic "GDPC"; selain itu anggap gagal.
	var head := FileAccess.open(tmp_path, FileAccess.READ)
	var magic := ""
	if head:
		magic = head.get_buffer(4).get_string_from_ascii()
		head.close()
	if magic != "GDPC":
		DirAccess.remove_absolute(tmp_path)
		_offline_fallback("File update tidak valid (bukan .pck).")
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
	# Loading screen nyata: muat scene utama di thread latar.
	_play_button.disabled = true
	_status.text = "Memuat world..."
	_progress.value = 0
	var err := ResourceLoader.load_threaded_request(UpdateConfig.MAIN_SCENE)
	if err != OK:
		get_tree().change_scene_to_file(UpdateConfig.MAIN_SCENE)
		return
	while true:
		var progress: Array = []
		var status := ResourceLoader.load_threaded_get_status(UpdateConfig.MAIN_SCENE, progress)
		if status == ResourceLoader.THREAD_LOAD_LOADED:
			_progress.value = 100
			var scene: PackedScene = ResourceLoader.load_threaded_get(UpdateConfig.MAIN_SCENE)
			get_tree().change_scene_to_packed(scene)
			return
		elif status == ResourceLoader.THREAD_LOAD_FAILED or status == ResourceLoader.THREAD_LOAD_INVALID_RESOURCE:
			get_tree().change_scene_to_file(UpdateConfig.MAIN_SCENE)
			return
		if progress.size() > 0:
			_progress.value = float(progress[0]) * 100.0
		await get_tree().process_frame


func _loading_shot() -> void:
	_status.text = "Memuat world..."
	_progress.value = 62
	await get_tree().create_timer(1.2).timeout
	await RenderingServer.frame_post_draw
	var img := get_viewport().get_texture().get_image()
	img.save_png("res://loading-screenshot.png")
	print("[launcher] loading screenshot tersimpan")
	get_tree().quit()
