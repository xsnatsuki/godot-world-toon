extends CharacterBody3D
## Pemain third-person sederhana: WASD gerak, Space lompat, Shift lari,
## mouse memutar kamera, Esc melepas mouse, klik untuk menangkap lagi.
## Di layar sentuh (Android): drag untuk memutar kamera, tombol sentuh
## ditangani UI di world.gd lewat variabel touch_move / touch_jump.

const SPEED := 6.2
const SPRINT_SPEED := 9.2
# Animasi run asli (Sprint_Loop, Universal Animation Library): root motion
# 5,5 m per siklus 0,667 dtk = 8,25 m/dtk. speed_scale animasi selalu
# = kecepatan horizontal nyata / 8,25 supaya langkah cocok dengan jarak
# tempuh di world (tidak ada foot sliding).
const RUN_ANIM_SPEED := 8.25
const RUN_CYCLE := 0.667
const RUN_STRIDE := 5.5
const JUMP_VELOCITY := 7.5
const GRAVITY := 22.0

var touch_move := Vector2.ZERO
var touch_jump := false
var stamina := 100.0
var in_water := false

var _cam_yaw := 0.0
var _cam_pitch := -0.13
var _camera: Camera3D
var _visual: Node3D
var _anchor: Node3D
var _walk_time := 0.0
var _time := 0.0
var _squash := 0.0
var _was_on_floor := true
var _prev_vy := 0.0
var _anim: AnimationPlayer
var _skeleton: Skeleton3D
var _state := "idle" # idle | run | jump_start | jump_loop | jump_land
var _land_time := 0.0
var _coyote := 0.0
var _jump_buffer := 0.0


func _ready() -> void:
	_camera = get_node_or_null("Camera3D")
	_visual = get_node_or_null("Visual")
	if _visual:
		_anchor = _visual.get_node_or_null("Anchor")
		_anim = _visual.find_child("AnimationPlayer", true, false) as AnimationPlayer
		_skeleton = _visual.find_child("Skeleton3D", true, false) as Skeleton3D
	if _anim:
		for anim_name in _anim.get_animation_list():
			var a := _anim.get_animation(anim_name)
			a.loop_mode = Animation.LOOP_LINEAR if anim_name.ends_with("run") else Animation.LOOP_NONE
		_apply_idle_pose()
	if DisplayServer.is_touchscreen_available():
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	else:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		_cam_yaw -= event.relative.x * 0.004
		_cam_pitch = clampf(_cam_pitch - event.relative.y * 0.004, -1.1, 0.45)
	elif event is InputEventScreenDrag:
		_cam_yaw -= event.relative.x * 0.006
		_cam_pitch = clampf(_cam_pitch - event.relative.y * 0.006, -1.1, 0.45)
	elif event.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif event is InputEventMouseButton and event.pressed \
			and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED \
			and not DisplayServer.is_touchscreen_available():
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _physics_process(delta: float) -> void:
	if not is_on_floor():
		velocity.y -= GRAVITY * delta

	var input_dir := Input.get_vector("move_left", "move_right", "move_forward", "move_back")
	if touch_move.length() > 0.1:
		input_dir = touch_move
	var basis_yaw := Basis(Vector3.UP, _cam_yaw)
	var direction := (basis_yaw * Vector3(input_dir.x, 0.0, input_dir.y))
	if direction.length() > 1.0:
		direction = direction.normalized()

	var want_sprint := Input.is_action_pressed("sprint") and direction.length() > 0.05
	if want_sprint and stamina > 1.0:
		stamina = maxf(0.0, stamina - delta * 22.0)
	else:
		stamina = minf(100.0, stamina + delta * 14.0)
	var speed := SPRINT_SPEED if (want_sprint and stamina > 1.0) else SPEED
	if in_water:
		speed *= 0.45
	var accel := 26.0 if is_on_floor() else 9.0
	if direction.length() > 0.05:
		velocity.x = move_toward(velocity.x, direction.x * speed, accel * delta)
		velocity.z = move_toward(velocity.z, direction.z * speed, accel * delta)
		# Badan menghadap arah jalan, berputar halus.
		var target_yaw := atan2(direction.x, direction.z)
		if _visual:
			_visual.rotation.y = lerp_angle(_visual.rotation.y, target_yaw, delta * 10.0)
	else:
		var decel := 30.0 if is_on_floor() else 4.0
		velocity.x = move_toward(velocity.x, 0.0, decel * delta)
		velocity.z = move_toward(velocity.z, 0.0, decel * delta)

	_coyote = 0.12 if is_on_floor() else maxf(0.0, _coyote - delta)
	if Input.is_action_just_pressed("jump") or touch_jump:
		_jump_buffer = 0.14
	else:
		_jump_buffer = maxf(0.0, _jump_buffer - delta)
	touch_jump = false
	if _jump_buffer > 0.0 and _coyote > 0.0:
		velocity.y = JUMP_VELOCITY
		_jump_buffer = 0.0
		_coyote = 0.0
		_set_state("jump_start")

	move_and_slide()
	# Dorong benda fisika (peti/tong/bola) saat menabraknya.
	for i in get_slide_collision_count():
		var col := get_slide_collision(i)
		var body := col.get_collider()
		if body is RigidBody3D:
			var push := -col.get_normal()
			push.y = 0.0
			if push.length() > 0.1:
				(body as RigidBody3D).apply_central_impulse(push.normalized() * 2.6)

	# Animasi: HANYA run + jump dari paket animasi yang dipakai.
	# Idle, transisi, dan pendaratan diatur logic + fisika di sini.
	_time += delta
	var h_speed := Vector2(velocity.x, velocity.z).length()
	var grounded := is_on_floor()
	if grounded and not _was_on_floor and _prev_vy < -2.5:
		_squash = clampf(-_prev_vy * 0.03, 0.1, 0.26)
		_land_time = 0.28
		_set_state("jump_land")
	_was_on_floor = grounded
	_prev_vy = velocity.y
	_squash = move_toward(_squash, 0.0, delta * 1.8)
	_land_time = maxf(0.0, _land_time - delta)
	if _anim:
		if not grounded:
			if velocity.y > 1.2:
				if _state != "jump_start":
					_set_state("jump_start")
			elif _state != "jump_loop":
				_set_state("jump_loop")
		elif _land_time > 0.0:
			pass # jump_land diputar sampai selesai, lalu logic mengambil alih
		elif h_speed > 0.4:
			if _state != "run":
				_set_state("run")
			# Sinkronisasi langkah: skala kecepatan animasi mengikuti
			# kecepatan nyata karakter di world.
			_anim.speed_scale = clampf(h_speed / RUN_ANIM_SPEED, 0.35, 1.6)
		else:
			if _state != "idle":
				_state = "idle"
				# Idle dari logic: pose santai diatur kode, napas dari skala.
				_apply_idle_pose()
	if _visual:
		var breathe := sin(_time * 1.8) * 0.012 if _state == "idle" else 0.0
		_visual.position.y = 0.0
		_visual.scale = Vector3(1.0 + _squash * 0.55, 1.0 - _squash + breathe, 1.0 + _squash * 0.55)
		# Kemiringan badan mengikuti akselerasi/kecepatan (logic fisika).
		var lean := clampf(h_speed / SPRINT_SPEED, 0.0, 1.0) * 0.10 if grounded else clampf(-velocity.y * 0.012, -0.08, 0.14)
		_visual.rotation.x = lerpf(_visual.rotation.x, lean, delta * 7.0)
		_visual.rotation.z = lerpf(_visual.rotation.z, 0.0, delta * 7.0)
	if _anchor:
		var sway := sin(_time * (2.0 + h_speed * 0.55)) * (0.03 + h_speed * 0.008)
		_anchor.rotation.z = 0.38 + sway
		_anchor.rotation.x = -0.12 + cos(_time * (2.0 + h_speed * 0.55)) * 0.04

	# Kamera third-person di belakang pemain.
	if _camera:
		var dist := 9.0
		var offset := Vector3(
			sin(_cam_yaw) * cos(_cam_pitch),
			-sin(_cam_pitch) + 0.35,
			cos(_cam_yaw) * cos(_cam_pitch)
		) * dist
		var target := global_position + Vector3.UP * 1.8
		_camera.global_position = target + offset
		_camera.look_at(target, Vector3.UP)


func _play(anim_name: String, blend: float) -> void:
	if not _anim:
		return
	for candidate in _anim.get_animation_list():
		if candidate.ends_with(anim_name):
			_anim.play(candidate, blend)
			return


func _set_state(next: String) -> void:
	_state = next
	match next:
		"run":
			_play("run", 0.16)
		"jump_start":
			_play("jump_start", 0.08)
			_anim.speed_scale = 2.1 # fase takeoff mengikuti fisika lompat
		"jump_loop":
			_play("jump_loop", 0.14)
			_anim.speed_scale = 1.0
		"jump_land":
			_play("jump_land", 0.07)
			_anim.speed_scale = 2.4 # pendaratan singkat, lalu kembali ke logic


func _apply_idle_pose() -> void:
	# Pose diam murni logic (bukan animasi luar): hentikan AnimationPlayer,
	# turunkan lengan dari T-pose, sedikit tekuk siku, badan tegak santai.
	if _anim:
		_anim.stop()
	if not _skeleton:
		return
	_skeleton.reset_bone_poses()
	for side in ["l", "r"]:
		var sign := -1.0 if side == "l" else 1.0
		var upper := _skeleton.find_bone("upperarm_" + side)
		if upper >= 0:
			var rest := _skeleton.get_bone_rest(upper).basis.get_rotation_quaternion()
			_skeleton.set_bone_pose_rotation(upper, Quaternion(Vector3.BACK, sign * 1.32) * rest)
		var lower := _skeleton.find_bone("lowerarm_" + side)
		if lower >= 0:
			var rest_l := _skeleton.get_bone_rest(lower).basis.get_rotation_quaternion()
			_skeleton.set_bone_pose_rotation(lower, Quaternion(Vector3.RIGHT, -0.28) * rest_l)
