extends Node3D
## World realistis v1.1.0 — aset CC0 Poly Haven (lihat assets/CREDITS.md).
## Material PBR bertekstur, HDRI sky, fog, fisika RigidBody3D (peti/tong/
## bola batu bisa didorong), kolam air memperlambat pemain, angin di
## dedaunan, matahari bergerak perlahan, interaksi pungut item (E),
## HUD item + stamina + prompt. Semua dibangun prosedural di _ready().

const PlayerScript := preload("res://scripts/player.gd")

var _rng := RandomNumberGenerator.new()
var _player: CharacterBody3D
var _sun: DirectionalLight3D
var _clouds: Array[Node3D] = []
var _pickups: Array[Dictionary] = []
var _items := 0
var _hud_items: Label
var _hud_prompt: Label
var _stamina_bar: ProgressBar
var _screenshot_mode := false
var _time := 0.0

func _pbr(tex_name: String, uv_scale := 1.0, tint := Color.WHITE) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = load("res://assets/textures/%s_diff.jpg" % tex_name)
	m.albedo_color = tint
	m.normal_enabled = true
	m.normal_texture = load("res://assets/textures/%s_nor.jpg" % tex_name)
	m.roughness_texture = load("res://assets/textures/%s_rough.jpg" % tex_name)
	m.roughness = 1.0
	m.uv1_scale = Vector3(uv_scale, uv_scale, uv_scale)
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m

func _foliage_mat() -> ShaderMaterial:
	var sh := Shader.new()
	sh.code = """
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rough_tex : filter_linear_mipmap, repeat_enable;
void vertex() {
	float sway = sin(TIME * 1.6 + VERTEX.x * 2.0 + VERTEX.z * 1.7) * 0.05;
	VERTEX.x += sway * clamp(VERTEX.y * 0.25, 0.0, 1.0);
	VERTEX.z += cos(TIME * 1.3 + VERTEX.x) * 0.03 * clamp(VERTEX.y * 0.25, 0.0, 1.0);
}
void fragment() {
	ALBEDO = texture(albedo_tex, UV * 2.0).rgb * vec3(0.5, 0.92, 0.42);
	NORMAL_MAP = texture(normal_tex, UV * 2.0).rgb;
	ROUGHNESS = texture(rough_tex, UV * 2.0).r;
	SPECULAR = 0.25;
}
"""
	var m := ShaderMaterial.new()
	m.shader = sh
	m.set_shader_parameter("albedo_tex", load("res://assets/textures/forest_leaves_03_diff.jpg"))
	m.set_shader_parameter("normal_tex", load("res://assets/textures/forest_leaves_03_nor.jpg"))
	m.set_shader_parameter("rough_tex", load("res://assets/textures/forest_leaves_03_rough.jpg"))
	return m

func _ready() -> void:
	_rng.seed = 20261227
	_screenshot_mode = "--eva-screenshot" in OS.get_cmdline_user_args()
	_build_environment()
	_build_ground()
	_build_path_and_pond()
	_build_hills()
	_build_vegetation()
	_build_props_physics()
	_build_pickups()
	_build_player()
	_build_hud()
	if _screenshot_mode:
		_take_screenshot()
	elif "--eva-physics-test" in OS.get_cmdline_user_args():
		_physics_test()

func _build_environment() -> void:
	var we := WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var pano := PanoramaSkyMaterial.new()
	pano.panorama = load("res://assets/hdri/sky.hdr")
	pano.energy_multiplier = 0.9
	sky.sky_material = pano
	env.sky = sky
	env.background_mode = Environment.BG_SKY
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.5
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.tonemap_exposure = 0.72
	env.tonemap_white = 1.1
	env.fog_enabled = true
	env.fog_light_color = Color(0.75, 0.83, 0.92)
	env.fog_density = 0.0035
	env.fog_sky_affect = 0.35
	env.adjustment_enabled = true
	env.adjustment_brightness = 0.97
	env.adjustment_contrast = 1.08
	env.adjustment_saturation = 1.06
	we.environment = env
	add_child(we)
	_sun = DirectionalLight3D.new()
	_sun.light_energy = 1.15
	_sun.light_color = Color(1.0, 0.95, 0.86)
	_sun.shadow_enabled = true
	_sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	_sun.directional_shadow_max_distance = 140.0
	_sun.rotation_degrees = Vector3(-52.0, -35.0, 0.0)
	add_child(_sun)
	var cloud_mat := StandardMaterial3D.new()
	cloud_mat.albedo_color = Color(1, 1, 1, 0.82)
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

func _static_box(size: Vector3, pos: Vector3, mat: Material) -> StaticBody3D:
	var body := StaticBody3D.new()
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
	add_child(body)
	return body

func _build_ground() -> void:
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(260, 260)
	ground.mesh = plane
	ground.material_override = _pbr("grass_ground", 90.0, Color(0.72, 0.84, 0.66))
	add_child(ground)
	var patch_mat := _pbr("leafy_grass", 10.0, Color(0.62, 0.8, 0.58, 0.55))
	patch_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	for i in 26:
		var patch := MeshInstance3D.new()
		var p := PlaneMesh.new()
		var s := _rng.randf_range(9.0, 22.0)
		p.size = Vector2(s, s)
		patch.mesh = p
		patch.material_override = patch_mat
		patch.position = Vector3(_rng.randf_range(-105, 105), 0.02, _rng.randf_range(-105, 105))
		patch.rotation.y = _rng.randf_range(0, TAU)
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

func _build_path_and_pond() -> void:
	var path_mat := _pbr("gravel_road", 3.0, Color(0.78, 0.74, 0.7))
	var prev := Vector3(0, 0, 46)
	for i in range(1, 15):
		var t := float(i) / 14.0
		var p := Vector3(sin(t * 3.4) * 14.0, 0, 46.0 - t * 105.0)
		var seg := MeshInstance3D.new()
		var plane := PlaneMesh.new()
		plane.size = Vector2(4.2, prev.distance_to(p) + 1.2)
		seg.mesh = plane
		seg.material_override = path_mat
		seg.position = (prev + p) * 0.5 + Vector3(0, 0.04, 0)
		seg.rotation.y = atan2(p.x - prev.x, p.z - prev.z)
		seg.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(seg)
		prev = p
	var pond_pos := Vector3(26, 0, -6)
	var rim := MeshInstance3D.new()
	var rim_mesh := CylinderMesh.new()
	rim_mesh.top_radius = 10.5
	rim_mesh.bottom_radius = 11.5
	rim_mesh.height = 0.5
	rim_mesh.radial_segments = 40
	rim.mesh = rim_mesh
	rim.material_override = _pbr("gray_rocks", 8.0)
	rim.position = pond_pos + Vector3(0, 0.12, 0)
	add_child(rim)
	var water := MeshInstance3D.new()
	var disc := CylinderMesh.new()
	disc.top_radius = 9.6
	disc.bottom_radius = 9.6
	disc.height = 0.18
	disc.radial_segments = 40
	water.mesh = disc
	var wm := StandardMaterial3D.new()
	wm.albedo_color = Color(0.16, 0.42, 0.58, 0.78)
	wm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	wm.metallic = 0.85
	wm.roughness = 0.08
	water.material_override = wm
	water.position = pond_pos + Vector3(0, 0.42, 0)
	add_child(water)
	var area := Area3D.new()
	var acol := CollisionShape3D.new()
	var cyl := CylinderShape3D.new()
	cyl.radius = 9.6
	cyl.height = 1.6
	acol.shape = cyl
	area.add_child(acol)
	area.position = pond_pos + Vector3(0, 0.6, 0)
	add_child(area)
	area.body_entered.connect(func(b: Node3D) -> void:
		if b == _player:
			_player.in_water = true)
	area.body_exited.connect(func(b: Node3D) -> void:
		if b == _player:
			_player.in_water = false)

func _build_hills() -> void:
	var hill_mat := _pbr("grass_ground", 30.0, Color(0.6, 0.78, 0.58))
	var rock_mat := _pbr("gray_rocks", 18.0)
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
		var mtn := MeshInstance3D.new()
		var cone := CylinderMesh.new()
		cone.top_radius = 2.0
		cone.bottom_radius = _rng.randf_range(34.0, 50.0)
		cone.height = _rng.randf_range(42.0, 62.0)
		cone.radial_segments = 9
		mtn.mesh = cone
		mtn.material_override = rock_mat
		mtn.position = Vector3(cos(ang) * 185.0, cone.height * 0.32, sin(ang) * 185.0)
		add_child(mtn)

func _tree(pos: Vector3, s: float, foliage: Material, bark: Material) -> void:
	var tree := Node3D.new()
	tree.position = pos
	tree.scale = Vector3.ONE * s
	tree.rotation.y = _rng.randf_range(0, TAU)
	var trunk := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.22
	cyl.bottom_radius = 0.42
	cyl.height = 3.4
	cyl.radial_segments = 10
	trunk.mesh = cyl
	trunk.material_override = bark
	trunk.position.y = 1.7
	tree.add_child(trunk)
	for i in 3:
		var branch := MeshInstance3D.new()
		var bc := CylinderMesh.new()
		bc.top_radius = 0.07
		bc.bottom_radius = 0.16
		bc.height = 1.9
		bc.radial_segments = 7
		branch.mesh = bc
		branch.material_override = bark
		branch.position = Vector3(0, 3.1, 0)
		branch.rotation = Vector3(_rng.randf_range(0.5, 0.9), TAU * i / 3.0, 0)
		branch.translate_object_local(Vector3(0, 0.8, 0))
		tree.add_child(branch)
	for i in 4:
		var crown := MeshInstance3D.new()
		var sph := SphereMesh.new()
		sph.radius = _rng.randf_range(1.5, 2.3)
		sph.height = sph.radius * 1.7
		sph.radial_segments = 18
		sph.rings = 12
		crown.mesh = sph
		crown.material_override = foliage
		crown.position = Vector3(_rng.randf_range(-1.1, 1.1), 4.4 + _rng.randf_range(0, 1.3), _rng.randf_range(-1.1, 1.1))
		tree.add_child(crown)
	add_child(tree)
	var body := StaticBody3D.new()
	var col := CollisionShape3D.new()
	var shape := CylinderShape3D.new()
	shape.radius = 0.5 * s
	shape.height = 3.4 * s
	col.shape = shape
	col.position.y = 1.7 * s
	body.add_child(col)
	body.position = pos
	add_child(body)

func _model_instance(path: String, pos: Vector3, s: float) -> Node3D:
	var scene: PackedScene = load(path)
	var inst: Node3D = scene.instantiate()
	inst.position = pos
	inst.scale = Vector3.ONE * s
	inst.rotation.y = _rng.randf_range(0, TAU)
	add_child(inst)
	return inst

func _build_vegetation() -> void:
	var foliage := _foliage_mat()
	var bark := _pbr("bark_brown_02", 2.0)
	var placed := 0
	var guard := 0
	while placed < 64 and guard < 600:
		guard += 1
		var p := Vector3(_rng.randf_range(-108, 108), 0, _rng.randf_range(-108, 108))
		if absf(p.x - sin(clampf((46.0 - p.z) / 105.0, 0.0, 1.0) * 3.4) * 14.0) < 5.5 and p.z < 50.0:
			continue
		if p.distance_to(Vector3(26, 0, -6)) < 14.0 or p.length() < 9.0:
			continue
		_tree(p, _rng.randf_range(0.85, 1.7), foliage, bark)
		placed += 1
	for i in 16:
		var p := Vector3(_rng.randf_range(-100, 100), 0, _rng.randf_range(-100, 100))
		if p.length() < 8.0:
			continue
		var s := _rng.randf_range(0.7, 2.4)
		_model_instance("res://assets/models/boulder_01/boulder_01.gltf", p + Vector3(0, 0.25 * s, 0), s)
		var body := StaticBody3D.new()
		var col := CollisionShape3D.new()
		var shape := SphereShape3D.new()
		shape.radius = 1.15 * s
		col.shape = shape
		col.position.y = 0.8 * s
		body.add_child(col)
		body.position = p
		add_child(body)
	for i in 7:
		var p := Vector3(_rng.randf_range(-80, 80), 0, _rng.randf_range(-80, 80))
		if p.length() > 10.0:
			_model_instance("res://assets/models/tree_stump_01/tree_stump_01.gltf", p, _rng.randf_range(0.9, 1.5))
	for i in 130:
		var p := Vector3(_rng.randf_range(-105, 105), 0, _rng.randf_range(-105, 105))
		if p.distance_to(Vector3(26, 0, -6)) < 10.5:
			continue
		_model_instance("res://assets/models/grass_medium_01/grass_medium_01.gltf", p, _rng.randf_range(0.7, 1.4))

func _rigid_model(path: String, pos: Vector3, s: float, shape: Shape3D, mass: float) -> RigidBody3D:
	var body := RigidBody3D.new()
	body.mass = mass
	var pm := PhysicsMaterial.new()
	pm.friction = 0.9
	pm.bounce = 0.08
	body.physics_material_override = pm
	var scene: PackedScene = load(path)
	var inst: Node3D = scene.instantiate()
	inst.scale = Vector3.ONE * s
	body.add_child(inst)
	var col := CollisionShape3D.new()
	col.shape = shape
	col.position.y = 0.55 * s
	body.add_child(col)
	body.position = pos
	add_child(body)
	return body

func _build_props_physics() -> void:
	var crate_shape := BoxShape3D.new()
	crate_shape.size = Vector3(1.1, 1.1, 1.1)
	var base := Vector3(6, 0, 14)
	for i in 3:
		_rigid_model("res://assets/models/wooden_crate_01/wooden_crate_01.gltf", base + Vector3(i * 1.25, 0.58, 0), 2.2, crate_shape, 6.0)
	_rigid_model("res://assets/models/wooden_crate_01/wooden_crate_01.gltf", base + Vector3(0.6, 1.72, 0), 2.2, crate_shape, 6.0)
	_rigid_model("res://assets/models/wooden_crate_01/wooden_crate_01.gltf", base + Vector3(1.85, 1.72, 0), 2.2, crate_shape, 6.0)
	var barrel_shape := CylinderShape3D.new()
	barrel_shape.radius = 0.42
	barrel_shape.height = 1.05
	for i in 3:
		_rigid_model("res://assets/models/wine_barrel_01/wine_barrel_01.gltf", Vector3(-7 + i * 1.3, 0.55, 10), 1.7, barrel_shape, 9.0)
	var ball := RigidBody3D.new()
	ball.mass = 40.0
	var bmi := MeshInstance3D.new()
	var bsph := SphereMesh.new()
	bsph.radius = 0.85
	bsph.height = 1.7
	bsph.radial_segments = 24
	bsph.rings = 16
	bmi.mesh = bsph
	bmi.material_override = _pbr("gray_rocks", 2.0)
	ball.add_child(bmi)
	var bcol := CollisionShape3D.new()
	var bshape := SphereShape3D.new()
	bshape.radius = 0.85
	bcol.shape = bshape
	ball.add_child(bcol)
	ball.position = Vector3(3, 0.9, 20)
	add_child(ball)
	var plank := _pbr("wood_planks", 2.0)
	_static_box(Vector3(5, 0.35, 5), Vector3(-12, 1.0, -14), plank)
	_static_box(Vector3(0.4, 1.0, 0.4), Vector3(-14.2, 0.5, -16.2), plank)
	_static_box(Vector3(0.4, 1.0, 0.4), Vector3(-9.8, 0.5, -16.2), plank)
	_static_box(Vector3(0.4, 1.0, 0.4), Vector3(-14.2, 0.5, -11.8), plank)
	_static_box(Vector3(0.4, 1.0, 0.4), Vector3(-9.8, 0.5, -11.8), plank)
	_static_box(Vector3(3.2, 0.3, 1.6), Vector3(-12, 0.45, -9.6), plank)

func _build_pickups() -> void:
	for i in 10:
		var p := Vector3(_rng.randf_range(-70, 70), 0.45, _rng.randf_range(-70, 70))
		if p.length() < 6.0:
			p.x += 12.0
		var apple := _model_instance("res://assets/models/food_apple_01/food_apple_01.gltf", p, 2.2)
		_pickups.append({"node": apple, "kind": "Apel", "taken": false, "base_y": 0.45})
	var cry_mat := StandardMaterial3D.new()
	cry_mat.albedo_color = Color(0.45, 0.85, 1.0)
	cry_mat.emission_enabled = true
	cry_mat.emission = Color(0.3, 0.75, 1.0)
	cry_mat.emission_energy_multiplier = 1.8
	cry_mat.metallic = 0.2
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

func _build_player() -> void:
	_player = CharacterBody3D.new()
	_player.set_script(PlayerScript)
	_player.floor_snap_length = 0.45
	_player.floor_max_angle = deg_to_rad(50.0)
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.42
	cap.height = 1.75
	col.shape = cap
	col.position.y = 0.9
	_player.add_child(col)
	var visual := Node3D.new()
	visual.name = "Visual"
	_player.add_child(visual)
	var cloth := StandardMaterial3D.new()
	cloth.albedo_color = Color(0.23, 0.34, 0.48)
	cloth.roughness = 0.85
	var skin := StandardMaterial3D.new()
	skin.albedo_color = Color(0.96, 0.76, 0.62)
	skin.roughness = 0.6
	var hair_mat := _pbr("bark_brown_02", 1.0, Color(1.25, 0.95, 0.55))
	var body := MeshInstance3D.new()
	var bcap := CapsuleMesh.new()
	bcap.radius = 0.4
	bcap.height = 1.25
	bcap.radial_segments = 20
	body.mesh = bcap
	body.material_override = cloth
	body.position.y = 0.95
	visual.add_child(body)
	var head := MeshInstance3D.new()
	var hsph := SphereMesh.new()
	hsph.radius = 0.31
	hsph.height = 0.62
	hsph.radial_segments = 24
	hsph.rings = 16
	head.mesh = hsph
	head.material_override = skin
	head.position.y = 1.86
	visual.add_child(head)
	var hair := MeshInstance3D.new()
	var hair_sph := SphereMesh.new()
	hair_sph.radius = 0.335
	hair_sph.height = 0.6
	hair_sph.radial_segments = 24
	hair_sph.rings = 16
	hair.mesh = hair_sph
	hair.material_override = hair_mat
	hair.position = Vector3(0, 1.95, -0.05)
	hair.scale = Vector3(1, 0.92, 1)
	visual.add_child(hair)
	var pack := MeshInstance3D.new()
	var pack_box := BoxMesh.new()
	pack_box.size = Vector3(0.52, 0.68, 0.3)
	pack.mesh = pack_box
	pack.material_override = _pbr("wood_planks", 1.0, Color(0.75, 0.62, 0.45))
	pack.position = Vector3(0, 1.12, -0.48)
	visual.add_child(pack)
	var cam := Camera3D.new()
	cam.name = "Camera3D"
	cam.fov = 62.0
	cam.far = 420.0
	_player.add_child(cam)
	_player.position = Vector3(0, 0.2, 34)
	add_child(_player)

func _build_hud() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)
	var panel := PanelContainer.new()
	panel.position = Vector2(18, 16)
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.05, 0.09, 0.13, 0.62)
	for c in ["corner_radius_top_left", "corner_radius_top_right", "corner_radius_bottom_left", "corner_radius_bottom_right"]:
		sb.set(c, 12)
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
	_hud_items.add_theme_color_override("font_color", Color.WHITE)
	vbox.add_child(_hud_items)
	var stam_label := Label.new()
	stam_label.text = "Stamina"
	stam_label.add_theme_font_size_override("font_size", 14)
	stam_label.add_theme_color_override("font_color", Color(1, 1, 1, 0.85))
	vbox.add_child(stam_label)
	_stamina_bar = ProgressBar.new()
	_stamina_bar.custom_minimum_size = Vector2(220, 14)
	_stamina_bar.max_value = 100
	_stamina_bar.value = 100
	_stamina_bar.show_percentage = false
	vbox.add_child(_stamina_bar)
	var help := Label.new()
	help.text = "WASD jalan • Shift lari • Space lompat • E pungut • dorong peti/tong!"
	help.position = Vector2(18, 660)
	help.add_theme_font_size_override("font_size", 17)
	help.add_theme_color_override("font_color", Color(1, 1, 1, 0.9))
	help.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.6))
	help.add_theme_constant_override("shadow_offset_x", 2)
	help.add_theme_constant_override("shadow_offset_y", 2)
	layer.add_child(help)
	_hud_prompt = Label.new()
	_hud_prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hud_prompt.position = Vector2(340, 560)
	_hud_prompt.size = Vector2(600, 40)
	_hud_prompt.add_theme_font_size_override("font_size", 26)
	_hud_prompt.add_theme_color_override("font_color", Color(1, 0.95, 0.75))
	_hud_prompt.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.7))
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
	await get_tree().create_timer(2.5).timeout
	await RenderingServer.frame_post_draw
	var img := get_viewport().get_texture().get_image()
	if img.save_png("res://screenshot.png") != OK:
		img.save_png("user://screenshot.png")
	print("[world] screenshot tersimpan")
	get_tree().quit()

func _physics_test() -> void:
	var crate_shape := BoxShape3D.new()
	crate_shape.size = Vector3(1.1, 1.1, 1.1)
	var crate := _rigid_model("res://assets/models/wooden_crate_01/wooden_crate_01.gltf", Vector3(0, 9, 24), 1.1, crate_shape, 6.0)
	await get_tree().create_timer(2.0).timeout
	print("[physics-test] peti y awal 9.0 -> y akhir %.2f (jatuh & mendarat: %s)" % [crate.global_position.y, str(crate.global_position.y < 2.0)])
	get_tree().quit()
