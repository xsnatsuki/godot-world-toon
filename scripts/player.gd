extends CharacterBody3D
## Pemain third-person sederhana: WASD gerak, Space lompat, Shift lari,
## mouse memutar kamera, Esc melepas mouse, klik untuk menangkap lagi.
## Di layar sentuh (Android): drag untuk memutar kamera, tombol sentuh
## ditangani UI di world.gd lewat variabel touch_move / touch_jump.

const SPEED := 7.0
const SPRINT_SPEED := 11.0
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


func _ready() -> void:
	_camera = get_node_or_null("Camera3D")
	_visual = get_node_or_null("Visual")
	if _visual:
		_anchor = _visual.get_node_or_null("Anchor")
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
	if direction.length() > 0.05:
		velocity.x = direction.x * speed
		velocity.z = direction.z * speed
		# Badan menghadap arah jalan, berputar halus.
		var target_yaw := atan2(direction.x, direction.z)
		if _visual:
			_visual.rotation.y = lerp_angle(_visual.rotation.y, target_yaw, delta * 10.0)
		_walk_time += delta * speed * 1.6
	else:
		velocity.x = move_toward(velocity.x, 0.0, speed * delta * 4.0)
		velocity.z = move_toward(velocity.z, 0.0, speed * delta * 4.0)

	if (Input.is_action_just_pressed("jump") or touch_jump) and is_on_floor():
		velocity.y = JUMP_VELOCITY
	touch_jump = false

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

	# Animasi prosedural Leviathan (mesh statis tanpa rig): bob + miring
	# saat jalan/lari, napas halus saat diam, squash saat mendarat,
	# stretch saat melompat, jangkar di punggung bergoyang.
	_time += delta
	if _visual:
		var moving := direction.length() > 0.05
		var grounded := is_on_floor()
		if grounded and not _was_on_floor and _prev_vy < -3.0:
			_squash = clampf(-_prev_vy * 0.035, 0.12, 0.3)
		_was_on_floor = grounded
		_prev_vy = velocity.y
		_squash = move_toward(_squash, 0.0, delta * 1.6)
		var stretch := clampf(velocity.y * 0.012, -0.06, 0.1) if not grounded else 0.0
		var breathe := sin(_time * 1.8) * 0.012 if not moving and grounded else 0.0
		var bob := absf(sin(_walk_time * 2.0)) * 0.09 if moving and grounded else 0.0
		_visual.position.y = bob
		var sy := 1.0 - _squash + stretch + breathe
		_visual.scale = Vector3(1.0 + _squash * 0.6, sy, 1.0 + _squash * 0.6)
		var lean := 0.14 if moving and grounded else (0.06 if not grounded else 0.0)
		if want_sprint and moving:
			lean = 0.22
		_visual.rotation.x = lerpf(_visual.rotation.x, lean, delta * 8.0)
		_visual.rotation.z = sin(_walk_time) * 0.05 if moving and grounded else lerpf(_visual.rotation.z, 0.0, delta * 8.0)
	if _anchor:
		var sway := sin(_walk_time * 2.0) * 0.09 if direction.length() > 0.05 else sin(_time * 1.8) * 0.025
		_anchor.rotation.z = 0.38 + sway
		_anchor.rotation.x = -0.12 + cos(_walk_time * 2.0) * (0.05 if direction.length() > 0.05 else 0.0)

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
