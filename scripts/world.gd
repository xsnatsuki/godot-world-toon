extends Node3D
## World datar style toon ala Genshin Impact, dibangun prosedural di _ready().
## Isi: padang rumput luas, jalan setapak melengkung, bukit, gunung bersalju,
## pohon toon + sakura, batu, semak, bunga, awan bergerak, langit biru cerah,
## matahari dengan bayangan lembut, dan pemain third-person.

const TOON_SHADER := preload("res://shaders/toon.gdshader")
const PLAYER_SCRIPT := preload("res://scripts/player.gd")

var _rng := RandomNumberGenerator.new()
var _materials: Dictionary = {}
var _clouds: Array[Node3D] = []
var _player: CharacterBody3D
var _screenshot_mode := false


func _ready() -> void:
	_rng.seed = 20261226
	_screenshot_mode = "--eva-screenshot" in OS.get_cmdline_user_args()
	_build_environment()
	_build_ground()
	_build_path()
	_build_hills_and_mountains()
	_build_vegetation()
	_build_clouds()
	_player = _build_player()
	_build_ui()
	if _screenshot_mode:
		_take_screenshot()


# ---------------------------------------------------------------- material

func _mat(color: Color, rim: float = 0.3) -> ShaderMaterial:
	var key := color.to_html() + "_" + str(rim)
	if _materials.has(key):
		return _materials[key]
	var m := ShaderMaterial.new()
	m.shader = TOON_SHADER
	m.set_shader_parameter("albedo", color)
	# Bayangan kebiruan khas anime: campur warna dasar dengan biru langit.
	var shadow := color.lerp(Color(0.45, 0.55, 0.95), 0.45).darkened(0.15)
	m.set_shader_parameter("shadow_tint", shadow)
	m.set_shader_parameter("rim_strength", rim)
	_materials[key] = m
	return m


func _mesh_instance(mesh: Mesh, color: Color, pos: Vector3,
		scale_v: Vector3 = Vector3.ONE, rot_y: float = 0.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = _mat(color)
	mi.position = pos
	mi.scale = scale_v
	mi.rotation.y = rot_y
	add_child(mi)
	return mi


func _sphere(radius: float, height: float = -1.0) -> SphereMesh:
	var s := SphereMesh.new()
	s.radius = radius
	s.height = height if height > 0.0 else radius * 2.0
	s.radial_segments = 20
	s.rings = 12
	return s


func _static_box(size: Vector3, pos: Vector3) -> void:
	var body := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	shape.shape = box
	body.add_child(shape)
	body.position = pos
	add_child(body)


func _static_sphere(radius: float, pos: Vector3) -> void:
	var body := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var sphere := SphereShape3D.new()
	sphere.radius = radius
	shape.shape = sphere
	body.add_child(shape)
	body.position = pos
	add_child(body)


# ---------------------------------------------------------------- lingkungan

func _build_environment() -> void:
	var world_env := WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.22, 0.55, 1.0)
	sky_mat.sky_horizon_color = Color(0.55, 0.8, 1.0)
	sky_mat.ground_bottom_color = Color(0.35, 0.65, 0.4)
	sky_mat.ground_horizon_color = Color(0.8, 0.92, 0.95)
	sky_mat.sun_angle_max = 25.0
	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.2
	env.fog_enabled = true
	env.fog_light_color = Color(0.78, 0.88, 1.0)
	env.fog_density = 0.0014
	env.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	env.adjustment_enabled = true
	env.adjustment_saturation = 1.12
	world_env.environment = env
	add_child(world_env)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-52.0, -38.0, 0.0)
	sun.light_color = Color(1.0, 0.96, 0.88)
	sun.light_energy = 0.95
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	sun.directional_shadow_max_distance = 160.0
	sun.shadow_blur = 1.6
	add_child(sun)


func _build_ground() -> void:
	# Tanah utama datar luas.
	var ground_mesh := PlaneMesh.new()
	ground_mesh.size = Vector2(420, 420)
	_mesh_instance(ground_mesh, Color(0.3, 0.68, 0.3), Vector3(0, 0, 0))
	_static_box(Vector3(420, 1, 420), Vector3(0, -0.5, 0))

	# Patch rumput variasi warna agar tidak monoton.
	var patch_mesh := CylinderMesh.new()
	patch_mesh.top_radius = 1.0
	patch_mesh.bottom_radius = 1.0
	patch_mesh.height = 0.04
	patch_mesh.radial_segments = 24
	var patch_colors := [Color(0.48, 0.84, 0.4), Color(0.36, 0.72, 0.34),
		Color(0.55, 0.86, 0.42), Color(0.4, 0.8, 0.48)]
	for i in 46:
		var r := _rng.randf_range(4.0, 13.0)
		var pos := Vector3(_rng.randf_range(-150, 150), 0.02, _rng.randf_range(-150, 150))
		_mesh_instance(patch_mesh, patch_colors[i % patch_colors.size()], pos, Vector3(r, 1, r * _rng.randf_range(0.6, 1.0)), _rng.randf_range(0, TAU))


func _build_path() -> void:
	# Jalan setapak melengkung dari segmen-segmen datar warna krem.
	var seg_mesh := BoxMesh.new()
	seg_mesh.size = Vector3(3.6, 0.06, 3.2)
	var cream := Color(0.78, 0.64, 0.42)
	for i in 84:
		var t := float(i) / 83.0
		var z := lerpf(70.0, -110.0, t)
		var x := sin(t * PI * 2.2) * 16.0
		var dx := cos(t * PI * 2.2) * 16.0 * PI * 2.2 / 180.0
		var mi := _mesh_instance(seg_mesh, cream, Vector3(x, 0.04, z))
		mi.rotation.y = atan2(dx, 1.0)


func _build_hills_and_mountains() -> void:
	# Bukit landai hijau di sekeliling padang.
	var hill_mesh := _sphere(1.0)
	var hill_colors := [Color(0.38, 0.74, 0.36), Color(0.44, 0.8, 0.4), Color(0.34, 0.7, 0.38)]
	for i in 14:
		var angle := TAU * float(i) / 14.0 + _rng.randf_range(-0.12, 0.12)
		var dist := _rng.randf_range(135.0, 185.0)
		var w := _rng.randf_range(38.0, 70.0)
		var h := _rng.randf_range(9.0, 20.0)
		var pos := Vector3(cos(angle) * dist, -h * 0.35, sin(angle) * dist)
		_mesh_instance(hill_mesh, hill_colors[i % 3], pos, Vector3(w, h, w * 0.8))

	# Gunung jauh biru-ungu dengan puncak salju putih.
	var mountain_mesh := CylinderMesh.new()
	mountain_mesh.top_radius = 0.0
	mountain_mesh.bottom_radius = 1.0
	mountain_mesh.height = 2.0
	mountain_mesh.radial_segments = 7
	var snow_mesh := CylinderMesh.new()
	snow_mesh.top_radius = 0.0
	snow_mesh.bottom_radius = 0.34
	snow_mesh.height = 0.68
	snow_mesh.radial_segments = 7
	var mountain_data := [
		[Vector3(-190, 0, -230), 95.0, 78.0],
		[Vector3(-60, 0, -265), 120.0, 98.0],
		[Vector3(90, 0, -245), 105.0, 86.0],
		[Vector3(210, 0, -190), 85.0, 66.0],
		[Vector3(-245, 0, -60), 90.0, 70.0],
		[Vector3(250, 0, 40), 95.0, 74.0],
	]
	for data in mountain_data:
		var pos: Vector3 = data[0]
		var w: float = data[1]
		var h: float = data[2]
		_mesh_instance(mountain_mesh, Color(0.42, 0.48, 0.78),
			Vector3(pos.x, h * 0.5 - 2.0, pos.z), Vector3(w, h * 0.5, w), _rng.randf_range(0, TAU))
		_mesh_instance(snow_mesh, Color(0.97, 0.98, 1.0),
			Vector3(pos.x, h - h * 0.17 - 2.0, pos.z), Vector3(w, h * 0.5, w), 0.0)


func _tree(pos: Vector3, sakura: bool) -> void:
	var s := _rng.randf_range(0.85, 1.45)
	var trunk_mesh := CylinderMesh.new()
	trunk_mesh.top_radius = 0.16 * s
	trunk_mesh.bottom_radius = 0.26 * s
	trunk_mesh.height = 1.9 * s
	trunk_mesh.radial_segments = 10
	_mesh_instance(trunk_mesh, Color(0.52, 0.36, 0.24), pos + Vector3(0, 0.95 * s, 0))

	var leaf_colors: Array[Color]
	if sakura:
		leaf_colors = [Color(0.94, 0.5, 0.66), Color(0.97, 0.62, 0.76), Color(0.9, 0.42, 0.6)]
	else:
		leaf_colors = [Color(0.24, 0.66, 0.32), Color(0.32, 0.74, 0.36), Color(0.2, 0.6, 0.34)]
	var blobs := [
		[Vector3(0, 2.7, 0), 1.45],
		[Vector3(0.85, 2.15, 0.25), 1.0],
		[Vector3(-0.8, 2.25, -0.3), 0.95],
		[Vector3(0.1, 3.45, -0.15), 0.95],
	]
	for i in blobs.size():
		var offset: Vector3 = blobs[i][0]
		var r: float = blobs[i][1]
		_mesh_instance(_sphere(r * s), leaf_colors[i % leaf_colors.size()],
			pos + offset * s, Vector3(1, 0.88, 1))
	_static_sphere(0.45 * s, pos + Vector3(0, 0.8, 0))


func _build_vegetation() -> void:
	# Pohon tersebar, hindari tengah jalan setapak dan titik spawn.
	var placed := 0
	var tries := 0
	while placed < 70 and tries < 600:
		tries += 1
		var pos := Vector3(_rng.randf_range(-130, 130), 0, _rng.randf_range(-130, 130))
		if pos.length() < 9.0:
			continue
		var path_x := sin(clampf((70.0 - pos.z) / 180.0, 0.0, 1.0) * PI * 2.2) * 16.0
		if absf(pos.x - path_x) < 5.0 and pos.z > -115.0 and pos.z < 75.0:
			continue
		_tree(pos, placed % 6 == 5)
		placed += 1

	# Pohon penanda dekat spawn & jalan biar pemandangan awal hidup.
	_tree(Vector3(-7, 0, 2), true)
	_tree(Vector3(9, 0, -6), false)
	_tree(Vector3(-11, 0, -18), false)
	_tree(Vector3(13, 0, -26), true)
	_tree(Vector3(-16, 0, 16), false)

	# Batu abu-abu toon.
	for i in 26:
		var pos := Vector3(_rng.randf_range(-120, 120), 0, _rng.randf_range(-120, 120))
		if pos.length() < 7.0:
			continue
		var r := _rng.randf_range(0.5, 1.6)
		var grey := Color(0.62, 0.66, 0.72).lerp(Color(0.45, 0.5, 0.6), _rng.randf())
		var rock := _mesh_instance(_sphere(r), grey, pos + Vector3(0, r * 0.35, 0),
			Vector3(1, _rng.randf_range(0.55, 0.8), _rng.randf_range(0.7, 1.0)), _rng.randf_range(0, TAU))
		rock.rotation.z = _rng.randf_range(-0.2, 0.2)
		if r > 0.9:
			_static_sphere(r * 0.8, pos + Vector3(0, r * 0.3, 0))

	# Semak hijau.
	for i in 40:
		var pos := Vector3(_rng.randf_range(-125, 125), 0, _rng.randf_range(-125, 125))
		var r := _rng.randf_range(0.45, 0.95)
		_mesh_instance(_sphere(r), Color(0.3, 0.7, 0.34).lerp(Color(0.45, 0.82, 0.4), _rng.randf()),
			pos + Vector3(0, r * 0.55, 0), Vector3(1.15, 0.75, 1.15))

	# Bunga kecil warna-warni: tangkai + kepala bola.
	var stem_mesh := CylinderMesh.new()
	stem_mesh.top_radius = 0.03
	stem_mesh.bottom_radius = 0.03
	stem_mesh.height = 0.42
	stem_mesh.radial_segments = 6
	var flower_colors := [Color(1, 0.45, 0.55), Color(1, 0.85, 0.3), Color(0.75, 0.55, 1),
		Color(1, 1, 1), Color(1, 0.6, 0.3), Color(0.5, 0.75, 1)]
	for i in 90:
		var pos := Vector3(_rng.randf_range(-110, 110), 0, _rng.randf_range(-110, 110))
		_mesh_instance(stem_mesh, Color(0.3, 0.65, 0.3), pos + Vector3(0, 0.21, 0))
		_mesh_instance(_sphere(0.13), flower_colors[i % flower_colors.size()],
			pos + Vector3(0, 0.48, 0), Vector3(1, 0.8, 1))

	# Rumpun rumput: kerucut kecil hijau terang.
	var grass_mesh := CylinderMesh.new()
	grass_mesh.top_radius = 0.0
	grass_mesh.bottom_radius = 0.22
	grass_mesh.height = 0.55
	grass_mesh.radial_segments = 7
	for i in 120:
		var pos := Vector3(_rng.randf_range(-115, 115), 0, _rng.randf_range(-115, 115))
		_mesh_instance(grass_mesh, Color(0.5, 0.88, 0.42).lerp(Color(0.35, 0.78, 0.38), _rng.randf()),
			pos + Vector3(0, 0.27, 0), Vector3.ONE * _rng.randf_range(0.8, 1.6), _rng.randf_range(0, TAU))


func _build_clouds() -> void:
	var cloud_mat := StandardMaterial3D.new()
	cloud_mat.albedo_color = Color(1, 1, 1, 0.96)
	cloud_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	for i in 12:
		var cloud := Node3D.new()
		cloud.position = Vector3(_rng.randf_range(-220, 220), _rng.randf_range(42, 68), _rng.randf_range(-240, 120))
		var puffs := _rng.randi_range(3, 5)
		for j in puffs:
			var mi := MeshInstance3D.new()
			var r := _rng.randf_range(4.0, 8.0)
			mi.mesh = _sphere(r)
			mi.material_override = cloud_mat
			mi.position = Vector3(j * _rng.randf_range(4.5, 6.5) - puffs * 2.6, _rng.randf_range(-0.8, 0.8), _rng.randf_range(-2, 2))
			mi.scale = Vector3(1.25, 0.5, 1.0)
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			cloud.add_child(mi)
		add_child(cloud)
		_clouds.append(cloud)


func _process(delta: float) -> void:
	for cloud in _clouds:
		cloud.position.x += delta * 1.6
		if cloud.position.x > 260.0:
			cloud.position.x = -260.0


# ---------------------------------------------------------------- pemain

func _build_player() -> CharacterBody3D:
	var player := CharacterBody3D.new()
	player.set_script(PLAYER_SCRIPT)
	player.position = Vector3(0, 1.2, 14)

	var collision := CollisionShape3D.new()
	var capsule := CapsuleShape3D.new()
	capsule.radius = 0.42
	capsule.height = 1.7
	collision.shape = capsule
	collision.position.y = 0.9
	player.add_child(collision)

	var visual := Node3D.new()
	visual.name = "Visual"
	visual.rotation.y = PI # menghadap jalan setapak & gunung di utara
	player.add_child(visual)

	var add_part := func(mesh: Mesh, color: Color, pos: Vector3, scale_v: Vector3 = Vector3.ONE) -> MeshInstance3D:
		var mi := MeshInstance3D.new()
		mi.mesh = mesh
		mi.material_override = _mat(color, 0.45)
		mi.position = pos
		mi.scale = scale_v
		visual.add_child(mi)
		return mi

	# Kaki + sepatu.
	var leg_mesh := CylinderMesh.new()
	leg_mesh.top_radius = 0.13
	leg_mesh.bottom_radius = 0.11
	leg_mesh.height = 0.62
	leg_mesh.radial_segments = 10
	add_part.call(leg_mesh, Color(0.25, 0.3, 0.55), Vector3(-0.17, 0.36, 0))
	add_part.call(leg_mesh, Color(0.25, 0.3, 0.55), Vector3(0.17, 0.36, 0))
	var shoe_mesh := BoxMesh.new()
	shoe_mesh.size = Vector3(0.24, 0.14, 0.38)
	add_part.call(shoe_mesh, Color(0.55, 0.32, 0.2), Vector3(-0.17, 0.07, 0.05))
	add_part.call(shoe_mesh, Color(0.55, 0.32, 0.2), Vector3(0.17, 0.07, 0.05))

	# Badan biru-putih (tunika petualang).
	var body_mesh := CylinderMesh.new()
	body_mesh.top_radius = 0.34
	body_mesh.bottom_radius = 0.46
	body_mesh.height = 0.85
	body_mesh.radial_segments = 14
	add_part.call(body_mesh, Color(0.2, 0.5, 0.95), Vector3(0, 1.05, 0))
	var belt_mesh := CylinderMesh.new()
	belt_mesh.top_radius = 0.45
	belt_mesh.bottom_radius = 0.47
	belt_mesh.height = 0.16
	belt_mesh.radial_segments = 14
	add_part.call(belt_mesh, Color(0.98, 0.97, 0.94), Vector3(0, 0.72, 0))
	# Syal putih.
	var scarf_mesh := CylinderMesh.new()
	scarf_mesh.top_radius = 0.3
	scarf_mesh.bottom_radius = 0.36
	scarf_mesh.height = 0.22
	scarf_mesh.radial_segments = 14
	add_part.call(scarf_mesh, Color(0.98, 0.97, 0.94), Vector3(0, 1.52, 0))

	# Lengan.
	var arm_mesh := CylinderMesh.new()
	arm_mesh.top_radius = 0.11
	arm_mesh.bottom_radius = 0.09
	arm_mesh.height = 0.68
	arm_mesh.radial_segments = 10
	var arm_l: MeshInstance3D = add_part.call(arm_mesh, Color(0.2, 0.5, 0.95), Vector3(-0.48, 1.12, 0))
	arm_l.rotation.z = 0.25
	var arm_r: MeshInstance3D = add_part.call(arm_mesh, Color(0.2, 0.5, 0.95), Vector3(0.48, 1.12, 0))
	arm_r.rotation.z = -0.25
	add_part.call(_sphere(0.11), Color(1.0, 0.85, 0.72), Vector3(-0.57, 0.78, 0))
	add_part.call(_sphere(0.11), Color(1.0, 0.85, 0.72), Vector3(0.57, 0.78, 0))

	# Kepala + rambut pirang + mata.
	add_part.call(_sphere(0.36), Color(1.0, 0.87, 0.74), Vector3(0, 1.95, 0))
	var hair: MeshInstance3D = add_part.call(_sphere(0.39), Color(0.98, 0.8, 0.35),
		Vector3(0, 2.06, -0.05), Vector3(1, 0.92, 1))
	hair.rotation.x = -0.25
	add_part.call(_sphere(0.2), Color(0.98, 0.8, 0.35), Vector3(-0.3, 1.78, -0.08), Vector3(0.7, 1.3, 0.7))
	add_part.call(_sphere(0.2), Color(0.98, 0.8, 0.35), Vector3(0.3, 1.78, -0.08), Vector3(0.7, 1.3, 0.7))
	add_part.call(_sphere(0.045), Color(0.15, 0.15, 0.25), Vector3(-0.13, 1.98, 0.33))
	add_part.call(_sphere(0.045), Color(0.15, 0.15, 0.25), Vector3(0.13, 1.98, 0.33))
	# Bunga kecil di rambut.
	add_part.call(_sphere(0.09), Color(1, 1, 1), Vector3(0.28, 2.24, 0.18), Vector3(1, 0.6, 1))
	add_part.call(_sphere(0.05), Color(1, 0.8, 0.3), Vector3(0.28, 2.27, 0.22))

	var camera := Camera3D.new()
	camera.name = "Camera3D"
	camera.fov = 62.0
	camera.far = 600.0
	player.add_child(camera)

	add_child(player)
	return player


# ---------------------------------------------------------------- UI

func _build_ui() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)

	var panel := PanelContainer.new()
	panel.position = Vector2(16, 16)
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.08, 0.14, 0.28, 0.55)
	style.corner_radius_top_left = 14
	style.corner_radius_top_right = 14
	style.corner_radius_bottom_left = 14
	style.corner_radius_bottom_right = 14
	style.content_margin_left = 16
	style.content_margin_right = 16
	style.content_margin_top = 12
	style.content_margin_bottom = 12
	panel.add_theme_stylebox_override("panel", style)
	layer.add_child(panel)

	var label := Label.new()
	label.text = "🌸 World Toon\nWASD / panah: jalan    Shift: lari\nSpace: lompat    Mouse: putar kamera\nEsc: lepas mouse, klik: tangkap lagi"
	label.add_theme_font_size_override("font_size", 18)
	label.add_theme_color_override("font_color", Color.WHITE)
	panel.add_child(label)

	if DisplayServer.is_touchscreen_available():
		_build_touch_controls(layer)


func _build_touch_controls(layer: CanvasLayer) -> void:
	# Tombol arah + lompat sederhana untuk Android.
	var make_btn := func(text: String, pos: Vector2) -> Button:
		var b := Button.new()
		b.text = text
		b.position = pos
		b.custom_minimum_size = Vector2(84, 84)
		b.size = Vector2(84, 84)
		b.add_theme_font_size_override("font_size", 34)
		b.modulate = Color(1, 1, 1, 0.75)
		layer.add_child(b)
		return b
	var vp := get_viewport().get_visible_rect().size
	var up: Button = make_btn.call("▲", Vector2(110, vp.y - 280))
	var down: Button = make_btn.call("▼", Vector2(110, vp.y - 110))
	var left: Button = make_btn.call("◀", Vector2(20, vp.y - 195))
	var right: Button = make_btn.call("▶", Vector2(200, vp.y - 195))
	var jump_btn: Button = make_btn.call("⤒", Vector2(vp.x - 120, vp.y - 160))
	var dirs := {up: Vector2(0, -1), down: Vector2(0, 1), left: Vector2(-1, 0), right: Vector2(1, 0)}
	for btn in dirs:
		var d: Vector2 = dirs[btn]
		btn.button_down.connect(func() -> void: _player.touch_move = d)
		btn.button_up.connect(func() -> void:
			if _player.touch_move == d:
				_player.touch_move = Vector2.ZERO)
	jump_btn.button_down.connect(func() -> void: _player.touch_jump = true)


# ---------------------------------------------------------------- screenshot

func _take_screenshot() -> void:
	# Beri waktu beberapa frame agar world + bayangan ter-render,
	# lalu simpan viewport ke PNG dan keluar. Dipakai untuk pengujian.
	await get_tree().create_timer(1.2).timeout
	await RenderingServer.frame_post_draw
	var img := get_viewport().get_texture().get_image()
	var path := "res://screenshot.png"
	if OS.has_feature("editor"):
		img.save_png(path)
	else:
		img.save_png("user://screenshot.png")
	print("[world] screenshot tersimpan")
	get_tree().quit()
