extends Node3D
## World MegaKit v1.2.101 — visual mengikuti referensi Zenless Zone Zero:
## toon shading bertingkat tegas (lit/shallow/shadow), outline inverted-hull
## nyaris hitam, rim light, palet kontras (panel gelap, lemon-kuning, lime),
## kamera dekat belakang bahu ala Genshin. Aset Stylized Nature + Medieval
## Village MegaKit (Quaternius, CC0), karakter Leviathan (aset Natsuki).
## Fisika RigidBody3D, stamina, pungut apel/kristal (E), HUD gaya ZZZ.

const PlayerScript := preload("res://scripts/player.gd")
const NATURE := "res://assets/megakit/nature/%s.gltf"
const VILLAGE := "res://assets/megakit/village/%s.gltf"
const POND_POS := Vector3(26, 0, -6)
const HOUSES := [Vector3(-15, 0, -12), Vector3(17, 0, -24), Vector3(-25, 0, 8)]

var _rng := RandomNumberGenerator.new()
var _player: CharacterBody3D
var _sun: DirectionalLight3D
var _clouds: Array[Node3D] = []
var _smoke: Array[Dictionary] = []
var _pickups: Array[Dictionary] = []
var _scene_cache: Dictionary = {}
var _items := 0
var _hud_layer: CanvasLayer
var _hud_items: Label
var _hud_prompt: Label
var _stamina_bar: ProgressBar
var _screenshot_mode := false
var _time := 0.0


func _flat(color: Color, rough := 0.95) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.roughness = rough
	m.metallic_specular = 0.25
	return m


func _scene(path: String) -> PackedScene:
	if not _scene_cache.has(path):
		_scene_cache[path] = load(path)
	return _scene_cache[path]


## Pasang model glTF. yaw < -100 artinya putar acak.
func _model(path: String, pos: Vector3, s: float, yaw := -999.0, parent: Node = null) -> Node3D:
	var inst: Node3D = _scene(path).instantiate()
	inst.position = pos
	inst.scale = Vector3.ONE * s
	inst.rotation.y = _rng.randf_range(0, TAU) if yaw < -100.0 else yaw
	(parent if parent else self).add_child(inst)
	return inst


func _ready() -> void:
	_rng.seed = 20261227
	_screenshot_mode = "--eva-screenshot" in OS.get_cmdline_user_args()
	_build_environment()
	_build_ground()
	_build_path_and_pond()
	_build_hills()
	_build_village()
	_build_vegetation()
	_build_props_physics()
	_build_pickups()
	_build_player()
	_apply_zzz_style()
	_build_hud()
	if _screenshot_mode:
		_take_screenshot()
	elif "--eva-physics-test" in OS.get_cmdline_user_args():
		_physics_test()


func _build_environment() -> void:
	var we := WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var proc := ProceduralSkyMaterial.new()
	proc.sky_top_color = Color(0.10, 0.42, 0.88)
	proc.sky_horizon_color = Color(0.62, 0.84, 1.0)
	proc.sky_curve = 0.1
	proc.sky_energy_multiplier = 0.9
	proc.ground_bottom_color = Color(0.32, 0.55, 0.32)
	proc.ground_horizon_color = Color(0.74, 0.89, 0.95)
	proc.ground_curve = 0.08
	proc.sun_angle_max = 25.0
	sky.sky_material = proc
	env.sky = sky
	env.background_mode = Environment.BG_SKY
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.30
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	env.fog_enabled = true
	env.fog_light_color = Color(0.66, 0.84, 1.0)
	env.fog_density = 0.0022
	env.fog_sky_affect = 0.3
	env.adjustment_enabled = true
	env.adjustment_brightness = 1.0
	env.adjustment_contrast = 1.12
	env.adjustment_saturation = 1.05
	we.environment = env
	add_child(we)
	_sun = DirectionalLight3D.new()
	_sun.light_energy = 1.08
	_sun.light_color = Color(1.0, 0.93, 0.8)
	_sun.shadow_enabled = true
	_sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	_sun.directional_shadow_max_distance = 140.0
	_sun.rotation_degrees = Vector3(-52.0, -35.0, 0.0)
	add_child(_sun)
	var cloud_mat := StandardMaterial3D.new()
	cloud_mat.albedo_color = Color(1, 1, 1, 0.9)
	cloud_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	cloud_mat.roughness = 1.0
	cloud_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	for i in 14:
		var cloud := Node3D.new()
		for j in 4:
			var puff := MeshInstance3D.new()
			var sph := SphereMesh.new()
			sph.radius = _rng.randf_range(3.0, 6.5)
			sph.height = sph.radius * 0.85
			sph.radial_segments = 16
			sph.rings = 8
			puff.mesh = sph
			puff.material_override = cloud_mat
			puff.position = Vector3(j * 4.2 - 6.0, _rng.randf_range(-0.6, 0.8), _rng.randf_range(-2.0, 2.0))
			puff.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			cloud.add_child(puff)
		cloud.position = Vector3(_rng.randf_range(-130, 130), _rng.randf_range(38, 55), _rng.randf_range(-130, 130))
		add_child(cloud)
		_clouds.append(cloud)


func _static_box(size: Vector3, pos: Vector3, mat: Material, parent: Node = null) -> StaticBody3D:
	var body := StaticBody3D.new()
	if mat:
		var mi := MeshInstance3D.new()
		var box := BoxMesh.new()
		box.size = size
		mi.mesh = box
		mi.material_override = mat
		body.add_child(mi)
	var col := CollisionShape3D.new()
	var shape := BoxShape3D.new()
	shape.size = size
	col.shape = shape
	body.add_child(col)
	body.position = pos
	(parent if parent else self).add_child(body)
	return body


func _build_ground() -> void:
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(260, 260)
	ground.mesh = plane
	ground.material_override = _flat(Color(0.11, 0.38, 0.17))
	add_child(ground)
	# Bercak rumput dua nada biar tanah tidak polos.
	var patch_cols := [Color(0.15, 0.48, 0.19, 0.55), Color(0.08, 0.34, 0.14, 0.55), Color(0.24, 0.55, 0.20, 0.45)]
	for i in 42:
		var patch := MeshInstance3D.new()
		var disc := CylinderMesh.new()
		var r := _rng.randf_range(4.0, 11.0)
		disc.top_radius = r
		disc.bottom_radius = r
		disc.height = 0.03
		disc.radial_segments = 24
		patch.mesh = disc
		var pm := _flat(patch_cols[i % patch_cols.size()])
		pm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		patch.material_override = pm
		patch.position = Vector3(_rng.randf_range(-110, 110), 0.015, _rng.randf_range(-110, 110))
		patch.scale.z = _rng.randf_range(0.6, 1.0)
		patch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(patch)
	var body := StaticBody3D.new()
	var col := CollisionShape3D.new()
	col.shape = WorldBoundaryShape3D.new()
	body.add_child(col)
	add_child(body)
	for dir in [Vector3(1, 0, 0), Vector3(-1, 0, 0), Vector3(0, 0, 1), Vector3(0, 0, -1)]:
		var wall := StaticBody3D.new()
		var c := CollisionShape3D.new()
		var bs := BoxShape3D.new()
		bs.size = Vector3(1, 12, 240) if dir.x != 0 else Vector3(240, 12, 1)
		c.shape = bs
		wall.add_child(c)
		wall.position = dir * 118.0 + Vector3(0, 5, 0)
		add_child(wall)


func _path_x(z: float) -> float:
	return sin(clampf((46.0 - z) / 105.0, 0.0, 1.0) * 3.4) * 14.0


func _blocked(p: Vector3, margin := 5.5) -> bool:
	if p.z < 50.0 and absf(p.x - _path_x(p.z)) < margin:
		return true
	if p.distance_to(POND_POS) < 14.0 or p.length() < 9.0:
		return true
	for h in HOUSES:
		if p.distance_to(h) < 9.0:
			return true
	return false


func _build_path_and_pond() -> void:
	var path_mat := _flat(Color(0.76, 0.61, 0.4))
	var prev := Vector3(0, 0, 46)
	for i in range(1, 15):
		var t := float(i) / 14.0
		var p := Vector3(sin(t * 3.4) * 14.0, 0, 46.0 - t * 105.0)
		var seg := MeshInstance3D.new()
		var plane := PlaneMesh.new()
		plane.size = Vector2(4.4, prev.distance_to(p) + 1.4)
		seg.mesh = plane
		seg.material_override = path_mat
		seg.position = (prev + p) * 0.5 + Vector3(0, 0.04, 0)
		seg.rotation.y = atan2(p.x - prev.x, p.z - prev.z)
		seg.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(seg)
		prev = p
	# Batu pijakan MegaKit di sepanjang jalan.
	for i in 26:
		var z := 42.0 - float(i) * 4.0
		var p := Vector3(_path_x(z) + _rng.randf_range(-1.2, 1.2), 0.05, z + _rng.randf_range(-1.0, 1.0))
		_model(NATURE % "RockPath_Round_Wide", p, _rng.randf_range(0.9, 1.3))
	# Kolam turquoise stylized.
	var rim := MeshInstance3D.new()
	var rim_mesh := CylinderMesh.new()
	rim_mesh.top_radius = 10.6
	rim_mesh.bottom_radius = 11.6
	rim_mesh.height = 0.5
	rim_mesh.radial_segments = 40
	rim.mesh = rim_mesh
	rim.material_override = _flat(Color(0.92, 0.82, 0.6))
	rim.position = POND_POS + Vector3(0, 0.1, 0)
	add_child(rim)
	var water := MeshInstance3D.new()
	var disc := CylinderMesh.new()
	disc.top_radius = 9.7
	disc.bottom_radius = 9.7
	disc.height = 0.18
	disc.radial_segments = 40
	water.mesh = disc
	var wm := StandardMaterial3D.new()
	wm.albedo_color = Color(0.18, 0.72, 0.85, 0.85)
	wm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	wm.metallic = 0.1
	wm.roughness = 0.12
	wm.emission_enabled = true
	wm.emission = Color(0.1, 0.45, 0.6)
	wm.emission_energy_multiplier = 0.35
	water.material_override = wm
	water.position = POND_POS + Vector3(0, 0.4, 0)
	add_child(water)
	# Teratai + batu + rumput tinggi di tepi kolam.
	for i in 7:
		var ang := _rng.randf_range(0, TAU)
		var r := _rng.randf_range(2.5, 7.5)
		var lily := MeshInstance3D.new()
		var lm := CylinderMesh.new()
		lm.top_radius = _rng.randf_range(0.5, 0.9)
		lm.bottom_radius = lm.top_radius
		lm.height = 0.06
		lm.radial_segments = 14
		lily.mesh = lm
		lily.material_override = _flat(Color(0.3, 0.68, 0.35))
		lily.position = POND_POS + Vector3(cos(ang) * r, 0.52, sin(ang) * r)
		add_child(lily)
	for i in 10:
		var ang := TAU * float(i) / 10.0 + _rng.randf_range(-0.15, 0.15)
		var p := POND_POS + Vector3(cos(ang) * 11.3, 0, sin(ang) * 11.3)
		_model(NATURE % ("Rock_Medium_%d" % (1 + i % 3)), p, _rng.randf_range(0.5, 0.9))
	for i in 14:
		var ang := _rng.randf_range(0, TAU)
		var p := POND_POS + Vector3(cos(ang) * 11.8, 0, sin(ang) * 11.8)
		_model(NATURE % "Grass_Wispy_Tall", p, _rng.randf_range(0.6, 0.9))
	var area := Area3D.new()
	var acol := CollisionShape3D.new()
	var cyl := CylinderShape3D.new()
	cyl.radius = 9.7
	cyl.height = 1.6
	acol.shape = cyl
	area.add_child(acol)
	area.position = POND_POS + Vector3(0, 0.6, 0)
	add_child(area)
	area.body_entered.connect(func(b: Node3D) -> void:
		if b == _player:
			_player.in_water = true)
	area.body_exited.connect(func(b: Node3D) -> void:
		if b == _player:
			_player.in_water = false)


func _build_hills() -> void:
	var hill_mat := _flat(Color(0.12, 0.42, 0.18))
	var mtn_mat := _flat(Color(0.42, 0.55, 0.76))
	var snow_mat := _flat(Color(0.97, 0.99, 1.0))
	for i in 9:
		var ang := TAU * float(i) / 9.0 + _rng.randf_range(-0.2, 0.2)
		var dist := _rng.randf_range(105.0, 140.0)
		var hill := MeshInstance3D.new()
		var sph := SphereMesh.new()
		sph.radius = _rng.randf_range(26.0, 44.0)
		sph.height = sph.radius * _rng.randf_range(0.55, 0.8)
		sph.radial_segments = 24
		sph.rings = 12
		hill.mesh = sph
		hill.material_override = hill_mat
		hill.position = Vector3(cos(ang) * dist, -sph.height * 0.32, sin(ang) * dist)
		add_child(hill)
	for i in 5:
		var ang := -2.4 + float(i) * 0.55
		var h := _rng.randf_range(42.0, 62.0)
		var mtn := MeshInstance3D.new()
		var cone := CylinderMesh.new()
		cone.top_radius = 2.0
		cone.bottom_radius = _rng.randf_range(34.0, 50.0)
		cone.height = h
		cone.radial_segments = 9
		mtn.mesh = cone
		mtn.material_override = mtn_mat
		mtn.position = Vector3(cos(ang) * 185.0, h * 0.32, sin(ang) * 185.0)
		add_child(mtn)
		var cap := MeshInstance3D.new()
		var cap_mesh := CylinderMesh.new()
		cap_mesh.top_radius = 2.1
		cap_mesh.bottom_radius = cone.bottom_radius * 0.26
		cap_mesh.height = h * 0.22
		cap_mesh.radial_segments = 9
		cap.mesh = cap_mesh
		cap.material_override = snow_mat
		cap.position = mtn.position + Vector3(0, h * 0.39, 0)
		add_child(cap)


## Rumah medieval modular: dinding 2m per potong, lebar 4, dalam depth (4/6).
func _house(pos: Vector3, yaw: float, depth: float, brick: bool) -> void:
	var house := Node3D.new()
	house.position = pos
	house.rotation.y = yaw
	add_child(house)
	var straight := "Wall_UnevenBrick_Straight" if brick else "Wall_Plaster_Straight"
	var door_wall := "Wall_UnevenBrick_Door_Flat" if brick else "Wall_Plaster_Door_Flat"
	var window := "Wall_UnevenBrick_Window_Wide_Flat" if brick else "Wall_Plaster_Window_Wide_Flat"
	var hd := depth * 0.5
	# Lantai kayu.
	for fx in [-1.0, 1.0]:
		var fz := -hd + 1.0
		while fz < hd:
			_model(VILLAGE % "Floor_WoodDark", Vector3(fx, 0.03, fz), 1.0, 0.0, house)
			fz += 2.0
	# Dinding depan (pintu + jendela) dan belakang.
	_model(VILLAGE % door_wall, Vector3(-1, 0, hd), 1.0, 0.0, house)
	_model(VILLAGE % window, Vector3(1, 0, hd), 1.0, 0.0, house)
	_model(VILLAGE % straight, Vector3(-1, 0, -hd), 1.0, PI, house)
	_model(VILLAGE % window, Vector3(1, 0, -hd), 1.0, PI, house)
	# Dinding samping.
	var side_count := int(depth / 2.0)
	for side in [-2.0, 2.0]:
		for i in side_count:
			var z := -hd + 1.0 + float(i) * 2.0
			var seg := window if i == side_count / 2 else straight
			_model(VILLAGE % seg, Vector3(side, 0, z), 1.0, PI * 0.5 if side > 0 else -PI * 0.5, house)
	# Tiang sudut, daun pintu, tanaman rambat.
	for cx in [-2.0, 2.0]:
		for cz in [-hd, hd]:
			_model(VILLAGE % "Corner_Exterior_Wood", Vector3(cx, 0, cz), 1.0, 0.0, house)
	_model(VILLAGE % "Door_1_Flat", Vector3(-1.51, 0.02, hd + 0.04), 1.0, 0.0, house)
	_model(VILLAGE % "Prop_Vine1", Vector3(1.85, 3.0, hd + 0.16), 1.0, 0.0, house)
	_model(VILLAGE % "Prop_Vine2", Vector3(-1.9, 3.0, hd + 0.16), 1.0, 0.0, house)
	# Atap + segitiga ujung (gable) + cerobong berasap.
	var roof := "Roof_RoundTiles_4x6" if depth > 5.0 else "Roof_RoundTiles_4x4"
	_model(VILLAGE % roof, Vector3(0, 3.08, 0), 1.0, 0.0, house)
	_model(VILLAGE % "Roof_Front_Brick4", Vector3(0, 3.02, hd - 0.12), 1.0, 0.0, house)
	_model(VILLAGE % "Roof_Front_Brick4", Vector3(0, 3.02, -hd + 0.12), 1.0, PI, house)
	_model(VILLAGE % ("Prop_Chimney2" if brick else "Prop_Chimney"), Vector3(1.1, 4.55, -hd * 0.45), 1.0, 0.0, house)
	var smoke_mat := StandardMaterial3D.new()
	smoke_mat.albedo_color = Color(1, 1, 1, 0.55)
	smoke_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	smoke_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	for i in 5:
		var puff := MeshInstance3D.new()
		var sph := SphereMesh.new()
		sph.radius = 0.32
		sph.height = 0.64
		sph.radial_segments = 12
		sph.rings = 8
		puff.mesh = sph
		puff.material_override = smoke_mat
		puff.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		house.add_child(puff)
		_smoke.append({"node": puff, "base": Vector3(1.1, 7.85, -hd * 0.45), "phase": float(i) / 5.0})
	# Interior gelap hangat: jendela terlihat menyala, tidak tembus pandang.
	var interior := MeshInstance3D.new()
	var ibox := BoxMesh.new()
	ibox.size = Vector3(3.7, 3.0, depth - 0.5)
	interior.mesh = ibox
	var imat := StandardMaterial3D.new()
	imat.albedo_color = Color(0.45, 0.32, 0.2)
	imat.emission_enabled = true
	imat.emission = Color(0.9, 0.6, 0.3)
	imat.emission_energy_multiplier = 0.35
	interior.material_override = imat
	interior.position.y = 1.5
	house.add_child(interior)
	# Tabrakan badan rumah (pintu dekoratif, belum bisa masuk).
	_static_box(Vector3(4.3, 3.4, depth + 0.3), Vector3(0, 1.7, 0), null, house)


func _fence_line(from: Vector3, to: Vector3) -> void:
	var dir := to - from
	var length := dir.length()
	var count := int(length / 2.0)
	var yaw := atan2(dir.x, dir.z) + PI * 0.5
	var variants := ["Prop_WoodenFence_Single", "Prop_WoodenFence_Extension1", "Prop_WoodenFence_Extension2"]
	for i in count:
		var p := from + dir * ((float(i) + 0.5) / float(count))
		_model(VILLAGE % variants[i % variants.size()], p, 1.0, yaw)
	var body := _static_box(Vector3(length, 0.85, 0.25), (from + to) * 0.5 + Vector3(0, 0.42, 0), null)
	body.rotation.y = atan2(dir.x, dir.z) - PI * 0.5


func _build_village() -> void:
	_house(HOUSES[0], 0.45, 6.0, false)
	_house(HOUSES[1], -0.35, 6.0, true)
	_house(HOUSES[2], 1.25, 4.0, false)
	# Gerobak kayu di dekat jalan.
	var wagon := Node3D.new()
	wagon.position = Vector3(7.5, 0, 4)
	wagon.rotation.y = 0.8
	add_child(wagon)
	_model(VILLAGE % "Prop_Wagon", Vector3.ZERO, 1.0, 0.0, wagon)
	_static_box(Vector3(2.0, 1.3, 4.2), Vector3(0, 0.65, -1.1), null, wagon)
	# Peti dekoratif + jamur di dekat rumah.
	_model(VILLAGE % "Prop_Crate", Vector3(-10.5, 0, -6.5), 1.0)
	_model(VILLAGE % "Prop_Crate", Vector3(-10.5, 1.06, -6.5), 0.9)
	_model(VILLAGE % "Prop_Crate", Vector3(12.5, 0, -18.5), 1.1)
	# Pagar kayu mengapit jalan dekat spawn + kebun rumah pertama.
	_fence_line(Vector3(-3.4, 0, 28), Vector3(-4.6, 0, 12))
	_fence_line(Vector3(3.6, 0, 28), Vector3(5.4, 0, 14))
	_fence_line(Vector3(-21, 0, -4), Vector3(-13, 0, -2.5))
	_fence_line(Vector3(-21, 0, -4), Vector3(-22.5, 0, -11))


func _scatter(count: int, fn: Callable) -> void:
	var placed := 0
	var guard := 0
	while placed < count and guard < count * 12:
		guard += 1
		var p := Vector3(_rng.randf_range(-95, 95), 0, _rng.randf_range(-95, 95))
		if _blocked(p):
			continue
		fn.call(p)
		placed += 1


func _tree_collision(p: Vector3, s: float) -> void:
	var body := StaticBody3D.new()
	var col := CollisionShape3D.new()
	var shape := CylinderShape3D.new()
	shape.radius = 0.45 * s
	shape.height = 3.2 * s
	col.shape = shape
	col.position.y = 1.6 * s
	body.add_child(col)
	body.position = p
	add_child(body)


func _build_vegetation() -> void:
	var commons := ["CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5"]
	_scatter(34, func(p: Vector3) -> void:
		var s := _rng.randf_range(0.9, 1.35)
		_model(NATURE % commons[_rng.randi_range(0, commons.size() - 1)], p, s)
		_tree_collision(p, s))
	var pines := ["Pine_1", "Pine_2", "Pine_3", "Pine_5"]
	_scatter(20, func(p: Vector3) -> void:
		var s := _rng.randf_range(0.9, 1.3)
		_model(NATURE % pines[_rng.randi_range(0, pines.size() - 1)], p, s)
		_tree_collision(p, s))
	_scatter(6, func(p: Vector3) -> void:
		var s := _rng.randf_range(0.38, 0.5)
		_model(NATURE % ("TwistedTree_%d" % _rng.randi_range(1, 3)), p, s)
		_tree_collision(p, s * 2.2))
	_scatter(2, func(p: Vector3) -> void:
		_model(NATURE % "DeadTree_1", p, _rng.randf_range(0.7, 0.9))
		_tree_collision(p, 0.8))
	_scatter(48, func(p: Vector3) -> void:
		var name := "Bush_Common_Flowers" if _rng.randf() < 0.4 else "Bush_Common"
		_model(NATURE % name, p, _rng.randf_range(0.8, 1.4)))
	var grasses := ["Grass_Common_Short", "Grass_Common_Tall", "Grass_Wispy_Short", "Grass_Wispy_Tall"]
	_scatter(220, func(p: Vector3) -> void:
		_model(NATURE % grasses[_rng.randi_range(0, grasses.size() - 1)], p, _rng.randf_range(0.45, 0.75)))
	_scatter(70, func(p: Vector3) -> void:
		var name := "Flower_3_Group" if _rng.randf() < 0.5 else "Flower_4_Group"
		_model(NATURE % name, p, _rng.randf_range(0.3, 0.45)))
	_scatter(18, func(p: Vector3) -> void:
		_model(NATURE % "Fern_1", p, _rng.randf_range(0.2, 0.32)))
	_scatter(36, func(p: Vector3) -> void:
		var name := "Clover_1" if _rng.randf() < 0.5 else "Plant_1"
		_model(NATURE % name, p, _rng.randf_range(0.35, 0.6)))
	_scatter(22, func(p: Vector3) -> void:
		_model(NATURE % "Mushroom_Common", p, _rng.randf_range(1.0, 1.9)))
	_scatter(16, func(p: Vector3) -> void:
		var s := _rng.randf_range(0.7, 1.5)
		_model(NATURE % ("Rock_Medium_%d" % _rng.randi_range(1, 3)), p, s)
		var body := StaticBody3D.new()
		var col := CollisionShape3D.new()
		var shape := SphereShape3D.new()
		shape.radius = 1.1 * s
		col.shape = shape
		col.position.y = 0.7 * s
		body.add_child(col)
		body.position = p
		add_child(body))
	_scatter(36, func(p: Vector3) -> void:
		var name := "Pebble_Round_1" if _rng.randf() < 0.5 else "Pebble_Round_3"
		_model(NATURE % name, p, _rng.randf_range(1.6, 3.2)))


func _rigid_model(path: String, pos: Vector3, s: float, shape: Shape3D, mass: float, col_y := 0.55) -> RigidBody3D:
	var body := RigidBody3D.new()
	body.mass = mass
	var pm := PhysicsMaterial.new()
	pm.friction = 0.9
	pm.bounce = 0.08
	body.physics_material_override = pm
	var inst: Node3D = _scene(path).instantiate()
	inst.scale = Vector3.ONE * s
	inst.position.y = -col_y * s
	body.add_child(inst)
	var col := CollisionShape3D.new()
	col.shape = shape
	body.add_child(col)
	body.position = pos
	add_child(body)
	return body


func _build_props_physics() -> void:
	var crate_shape := BoxShape3D.new()
	crate_shape.size = Vector3(1.05, 1.05, 1.05)
	var base := Vector3(6, 0, 15)
	for i in 3:
		_rigid_model(VILLAGE % "Prop_Crate", base + Vector3(i * 1.15, 0.55, 0), 1.0, crate_shape, 6.0, 0.53)
	_rigid_model(VILLAGE % "Prop_Crate", base + Vector3(0.58, 1.62, 0), 1.0, crate_shape, 6.0, 0.53)
	_rigid_model(VILLAGE % "Prop_Crate", base + Vector3(1.73, 1.62, 0), 1.0, crate_shape, 6.0, 0.53)
	var barrel_shape := CylinderShape3D.new()
	barrel_shape.radius = 0.42
	barrel_shape.height = 1.05
	for i in 3:
		_rigid_model("res://assets/models/wine_barrel_01/wine_barrel_01.gltf", Vector3(-7 + i * 1.3, 0.55, 11), 1.7, barrel_shape, 9.0, 0.436)
	var ball := RigidBody3D.new()
	ball.mass = 40.0
	var bmi := MeshInstance3D.new()
	var bsph := SphereMesh.new()
	bsph.radius = 0.85
	bsph.height = 1.7
	bsph.radial_segments = 24
	bsph.rings = 16
	bmi.mesh = bsph
	bmi.material_override = _flat(Color(0.45, 0.52, 0.66))
	ball.add_child(bmi)
	var bcol := CollisionShape3D.new()
	var bshape := SphereShape3D.new()
	bshape.radius = 0.85
	bcol.shape = bshape
	ball.add_child(bcol)
	ball.position = Vector3(3, 0.9, 21)
	add_child(ball)
	# Panggung kayu kecil buat lompat-lompat.
	var plank := _flat(Color(0.72, 0.52, 0.34))
	_static_box(Vector3(5, 0.35, 5), Vector3(-12, 1.0, -20), plank)
	for sx in [-14.2, -9.8]:
		for sz in [-22.2, -17.8]:
			_static_box(Vector3(0.4, 1.0, 0.4), Vector3(sx, 0.5, sz), plank)
	_static_box(Vector3(3.2, 0.3, 1.6), Vector3(-12, 0.45, -15.6), plank)


func _build_pickups() -> void:
	for i in 10:
		var p := Vector3(_rng.randf_range(-70, 70), 0.45, _rng.randf_range(-70, 70))
		if p.length() < 6.0:
			p.x += 12.0
		var apple := _model("res://assets/models/food_apple_01/food_apple_01.gltf", p, 2.2)
		_pickups.append({"node": apple, "kind": "Apel", "taken": false, "base_y": 0.45})
	var cry_mat := StandardMaterial3D.new()
	cry_mat.albedo_color = Color(0.5, 0.88, 1.0)
	cry_mat.emission_enabled = true
	cry_mat.emission = Color(0.3, 0.75, 1.0)
	cry_mat.emission_energy_multiplier = 1.6
	cry_mat.roughness = 0.15
	for i in 6:
		var p := Vector3(_rng.randf_range(-85, 85), 0.8, _rng.randf_range(-85, 85))
		if p.length() < 8.0:
			p.z -= 16.0
		var holder := Node3D.new()
		var mi := MeshInstance3D.new()
		var prism := PrismMesh.new()
		prism.size = Vector3(0.55, 1.5, 0.55)
		mi.mesh = prism
		mi.material_override = cry_mat
		mi.rotation.z = PI
		holder.add_child(mi)
		holder.position = p
		add_child(holder)
		_pickups.append({"node": holder, "kind": "Kristal", "taken": false, "base_y": 0.8})


func _leviathan_part(mesh_name: String, tex_name: String) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = load("res://assets/leviathan/%s.obj" % mesh_name)
	var m := StandardMaterial3D.new()
	m.albedo_texture = load("res://assets/leviathan/%s.png" % tex_name)
	m.roughness = 0.82
	m.metallic_specular = 0.22
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	mi.material_override = m
	return mi


func _build_player() -> void:
	_player = CharacterBody3D.new()
	_player.set_script(PlayerScript)
	_player.floor_snap_length = 0.45
	_player.floor_max_angle = deg_to_rad(50.0)
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.38
	cap.height = 1.7
	col.shape = cap
	col.position.y = 0.88
	_player.add_child(col)
	var visual := Node3D.new()
	visual.name = "Visual"
	visual.rotation.y = PI # menghadap desa (-Z) saat spawn
	_player.add_child(visual)
	# Leviathan ber-rig (leviathan.glb): mesh Leviathan di-skin ke skeleton
	# Universal Animation Library, hanya animasi run + jump yang dibawa.
	# Sisanya (idle/transisi/pendaratan) diatur logic + fisika di player.gd.
	var model: Node3D = load("res://assets/leviathan/leviathan.glb").instantiate()
	model.name = "Model"
	visual.add_child(model)
	# Senjata jangkar di punggung dihilangkan atas permintaan Natsuki (v1.2.101).
	var cam := Camera3D.new()
	cam.name = "Camera3D"
	cam.fov = 52.0 # FOV kamera Genshin-like, karakter ~1/3 tinggi layar
	cam.far = 420.0
	_player.add_child(cam)
	_player.position = Vector3(0, 0.2, 34)
	add_child(_player)


## Gaya visual Zenless Zone Zero (referensi: toon lighting lit/shallow/shadow
## bands + outline + rim light dari shader ZZZ; UI panel nyaris hitam, huruf
## lemon-kuning, aksen acid-lime). Diterapkan ke semua mesh: material jadi
## DIFFUSE_TOON + SPECULAR_TOON + rim, outline inverted-hull sebagai next_pass
## untuk karakter dan model (bukan tanah/jalan/kolam/awan/asap).
var _zzz_mat_cache: Dictionary = {}
var _outline_mat: ShaderMaterial


func _zzz_material(src: Material, with_outline: bool) -> Material:
	if not src is BaseMaterial3D:
		return src
	var key := str(src.get_instance_id()) + ("_o" if with_outline else "_n")
	if _zzz_mat_cache.has(key):
		return _zzz_mat_cache[key]
	var m := (src as BaseMaterial3D).duplicate() as BaseMaterial3D
	m.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
	m.specular_mode = BaseMaterial3D.SPECULAR_TOON
	m.rim_enabled = true
	m.rim = 0.55
	m.rim_tint = 0.65
	if with_outline and m.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED:
		if not _outline_mat:
			_outline_mat = ShaderMaterial.new()
			_outline_mat.shader = load("res://shaders/outline.gdshader")
		m.next_pass = _outline_mat
	_zzz_mat_cache[key] = m
	return m


func _apply_zzz_style() -> void:
	var stack: Array[Node] = [self]
	while not stack.is_empty():
		var node: Node = stack.pop_back()
		for child in node.get_children():
			stack.append(child)
		if node is MeshInstance3D:
			var mi := node as MeshInstance3D
			# Outline hanya untuk karakter + model bervolume; permukaan datar
			# besar (tanah, jalan, kolam, awan) cukup toon shading saja.
			var aabb := mi.get_aabb()
			var flat := aabb.size.y < 0.6 and (aabb.size.x > 6.0 or aabb.size.z > 6.0)
			var with_outline := not flat and mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			if mi.material_override:
				mi.material_override = _zzz_material(mi.material_override, with_outline)
			if mi.mesh:
				for surf in mi.mesh.get_surface_count():
					var sm := mi.get_surface_override_material(surf)
					if not sm:
						sm = mi.mesh.surface_get_material(surf)
					if sm:
						mi.set_surface_override_material(surf, _zzz_material(sm, with_outline))


func _build_hud() -> void:
	var layer := CanvasLayer.new()
	_hud_layer = layer
	add_child(layer)
	var panel := PanelContainer.new()
	panel.position = Vector2(18, 16)
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.05, 0.05, 0.07, 0.88) # panel nyaris hitam ala ZZZ
	sb.border_color = Color(0.98, 0.85, 0.10) # lemon-kuning ZZZ
	sb.set_border_width_all(2)
	sb.set_corner_radius_all(4) # sudut tegas, bukan membulat
	sb.content_margin_left = 16
	sb.content_margin_right = 16
	sb.content_margin_top = 10
	sb.content_margin_bottom = 10
	panel.add_theme_stylebox_override("panel", sb)
	layer.add_child(panel)
	var vbox := VBoxContainer.new()
	panel.add_child(vbox)
	_hud_items = Label.new()
	_hud_items.text = "🍎 Item terkumpul: 0"
	_hud_items.add_theme_font_size_override("font_size", 22)
	_hud_items.add_theme_color_override("font_color", Color(0.98, 0.88, 0.15))
	vbox.add_child(_hud_items)
	var stam_label := Label.new()
	stam_label.text = "Stamina"
	stam_label.add_theme_font_size_override("font_size", 14)
	stam_label.add_theme_color_override("font_color", Color(0.92, 0.94, 0.96))
	vbox.add_child(stam_label)
	_stamina_bar = ProgressBar.new()
	_stamina_bar.custom_minimum_size = Vector2(220, 14)
	_stamina_bar.max_value = 100
	_stamina_bar.value = 100
	_stamina_bar.show_percentage = false
	var bar_bg := StyleBoxFlat.new()
	bar_bg.bg_color = Color(0.16, 0.16, 0.19)
	bar_bg.set_corner_radius_all(7)
	var bar_fill := StyleBoxFlat.new()
	bar_fill.bg_color = Color(0.62, 0.92, 0.18) # acid-lime ZZZ
	bar_fill.set_corner_radius_all(7)
	_stamina_bar.add_theme_stylebox_override("background", bar_bg)
	_stamina_bar.add_theme_stylebox_override("fill", bar_fill)
	vbox.add_child(_stamina_bar)
	var help := Label.new()
	help.text = "WASD jalan • Shift sprint • Space lompat • E pungut • scroll zoom • dorong peti/tong!"
	help.position = Vector2(18, 660)
	help.add_theme_font_size_override("font_size", 17)
	help.add_theme_color_override("font_color", Color.WHITE)
	help.add_theme_color_override("font_shadow_color", Color(0.03, 0.03, 0.04, 0.9))
	help.add_theme_constant_override("shadow_offset_x", 2)
	help.add_theme_constant_override("shadow_offset_y", 2)
	layer.add_child(help)
	_hud_prompt = Label.new()
	_hud_prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hud_prompt.position = Vector2(340, 560)
	_hud_prompt.size = Vector2(600, 40)
	_hud_prompt.add_theme_font_size_override("font_size", 26)
	_hud_prompt.add_theme_color_override("font_color", Color(0.98, 0.88, 0.15))
	_hud_prompt.add_theme_color_override("font_shadow_color", Color(0.03, 0.03, 0.04, 0.9))
	_hud_prompt.add_theme_constant_override("shadow_offset_x", 2)
	_hud_prompt.add_theme_constant_override("shadow_offset_y", 2)
	layer.add_child(_hud_prompt)
	var dot := Label.new()
	dot.text = "•"
	dot.position = Vector2(632, 338)
	dot.add_theme_font_size_override("font_size", 28)
	dot.add_theme_color_override("font_color", Color(1, 1, 1, 0.85))
	layer.add_child(dot)
	if DisplayServer.is_touchscreen_available():
		_build_touch_controls(layer)


func _build_touch_controls(layer: CanvasLayer) -> void:
	var vp := get_viewport().get_visible_rect().size
	var make_btn := func(text: String, pos: Vector2) -> Button:
		var b := Button.new()
		b.text = text
		b.position = pos
		b.custom_minimum_size = Vector2(84, 84)
		b.add_theme_font_size_override("font_size", 34)
		b.modulate = Color(1, 1, 1, 0.75)
		layer.add_child(b)
		return b
	var up: Button = make_btn.call("▲", Vector2(110, vp.y - 280))
	var down: Button = make_btn.call("▼", Vector2(110, vp.y - 110))
	var left: Button = make_btn.call("◀", Vector2(20, vp.y - 195))
	var right: Button = make_btn.call("▶", Vector2(200, vp.y - 195))
	var jump_btn: Button = make_btn.call("⤒", Vector2(vp.x - 120, vp.y - 160))
	var act_btn: Button = make_btn.call("E", Vector2(vp.x - 220, vp.y - 160))
	for pair in [[up, Vector2(0, -1)], [down, Vector2(0, 1)], [left, Vector2(-1, 0)], [right, Vector2(1, 0)]]:
		var btn: Button = pair[0]
		var d: Vector2 = pair[1]
		btn.button_down.connect(func() -> void: _player.touch_move = d)
		btn.button_up.connect(func() -> void:
			if _player.touch_move == d:
				_player.touch_move = Vector2.ZERO)
	jump_btn.button_down.connect(func() -> void: _player.touch_jump = true)
	act_btn.button_down.connect(func() -> void: _try_pickup())


func _nearest_pickup() -> Dictionary:
	var best: Dictionary = {}
	var best_dist := 3.2
	for pk in _pickups:
		if pk["taken"]:
			continue
		var node: Node3D = pk["node"]
		var d := _player.global_position.distance_to(node.global_position)
		if d < best_dist:
			best_dist = d
			best = pk
	return best


func _try_pickup() -> void:
	var pk := _nearest_pickup()
	if pk.is_empty():
		return
	pk["taken"] = true
	(pk["node"] as Node3D).queue_free()
	_items += 1
	_hud_items.text = "🍎 Item terkumpul: %d" % _items
	_hud_prompt.text = "Dapat %s!" % pk["kind"]


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("interact"):
		_try_pickup()


func _process(delta: float) -> void:
	_time += delta
	if _sun:
		_sun.rotation_degrees.y = -35.0 + sin(_time * 0.01) * 14.0
		_sun.rotation_degrees.x = -52.0 + sin(_time * 0.007) * 7.0
	for cloud in _clouds:
		cloud.position.x += delta * 1.6
		if cloud.position.x > 150.0:
			cloud.position.x = -150.0
	for s in _smoke:
		var puff: Node3D = s["node"]
		var t := fmod(_time * 0.14 + s["phase"], 1.0)
		puff.position = s["base"] + Vector3(t * 1.6, t * 2.6, 0)
		var sc := 0.6 + t * 1.5
		puff.scale = Vector3.ONE * sc
	for pk in _pickups:
		if pk["taken"]:
			continue
		var node: Node3D = pk["node"]
		node.rotation.y += delta * 1.4
		node.position.y = pk["base_y"] + sin(_time * 2.2 + node.position.x) * 0.14
	if _player and _stamina_bar:
		_stamina_bar.value = _player.stamina
		var pk := _nearest_pickup()
		if not pk.is_empty():
			_hud_prompt.text = "Tekan E untuk memungut %s" % pk["kind"]
		elif not _hud_prompt.text.begins_with("Dapat"):
			_hud_prompt.text = ""


func _take_screenshot() -> void:
	if _hud_layer and not "--eva-closeup" in OS.get_cmdline_user_args():
		_hud_layer.visible = false
	# Pose bagus buat screenshot: Leviathan di jalan, desa + kolam di depan.
	_player.position = Vector3(0.0, 0.2, 14)
	_player.set("_cam_yaw", 0.38)
	_player.set("_cam_pitch", 0.02)
	var visual := _player.get_node("Visual") as Node3D
	visual.rotation.y = PI + 0.35
	if "--eva-closeup" in OS.get_cmdline_user_args():
		# Verifikasi muka Leviathan dari depan (zoom FOV).
		_player.set("_cam_yaw", PI + 0.35)
		visual.rotation.y = PI
		(_player.get_node("Camera3D") as Camera3D).fov = 26.0
	await get_tree().create_timer(1.2).timeout
	var shot_name := "screenshot.png"
	if "--eva-run" in OS.get_cmdline_user_args() or "--eva-jump" in OS.get_cmdline_user_args() or "--eva-walk" in OS.get_cmdline_user_args():
		# Pose verifikasi animasi: kamera samping dekat, karakter di jalan.
		_player.position = Vector3(0.0, 0.2, 14)
		_player.set("_cam_yaw", PI / 2.0)
		_player.set("_cam_pitch", -0.02)
		_player.set("_cam_dist", 3.4)
		_player.set("_cam_init", false)
		visual.rotation.y = PI
		_player.velocity = Vector3.ZERO
		var anim := _player.get_node("Visual").find_child("AnimationPlayer", true, false) as AnimationPlayer
		if "--eva-walk" in OS.get_cmdline_user_args():
			shot_name = "walk-screenshot.png"
			_player.call("_set_state", "walk")
			if anim:
				anim.seek(0.85, true)
				anim.speed_scale = 0.0
		elif "--eva-run" in OS.get_cmdline_user_args():
			shot_name = "run-screenshot.png"
			_player.call("_set_state", "run")
			if anim:
				anim.seek(0.45, true)
				anim.speed_scale = 0.0
		else:
			shot_name = "jump-screenshot.png"
			_player.position.y = 1.6
			_player.call("_set_state", "jump_loop")
			if anim:
				anim.seek(0.5, true)
				anim.speed_scale = 0.0
		_player.call("_update_camera", 0.016)
		print("[shot] cam=", (_player.get_node("Camera3D") as Camera3D).global_position, " player=", _player.global_position, " yaw=", _player.get("_cam_yaw"))
		await get_tree().create_timer(0.25).timeout
	else:
		await get_tree().create_timer(1.3).timeout
	await RenderingServer.frame_post_draw
	var img := get_viewport().get_texture().get_image()
	if img.save_png("res://" + shot_name) != OK:
		img.save_png("user://" + shot_name)
	print("[world] screenshot tersimpan")
	get_tree().quit()


func _physics_test() -> void:
	var crate_shape := BoxShape3D.new()
	crate_shape.size = Vector3(1.05, 1.05, 1.05)
	var crate := _rigid_model(VILLAGE % "Prop_Crate", Vector3(0, 9, 24), 1.0, crate_shape, 6.0, 0.53)
	await get_tree().create_timer(2.0).timeout
	print("[physics-test] peti y awal 9.0 -> y akhir %.2f (jatuh & mendarat: %s)" % [crate.global_position.y, str(crate.global_position.y < 2.0)])
	get_tree().quit()
