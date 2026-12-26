extends CharacterBody3D
## Pemain third-person gaya Genshin/ZZZ v1.2.101.
## Kamera dekat di belakang bahu (jarak bawaan 5,0 m, FOV 52 — referensi:
## Default Camera Distance Genshin 4,5-6,0; karakter ~1/3 tinggi layar).
## Animasi FULL dari Universal Animation Library (Drive Natsuki):
## idle -> walk -> jog -> run (sprint) -> jump_start/loop/land, blend halus,
## speed_scale = kecepatan nyata / kecepatan root motion asli tiap animasi
## (walk 1,3m/1,333dtk=0,98 m/dtk, jog 5,0m/0,933dtk=5,36 m/dtk,
##  sprint 5,5m/0,667dtk=8,25 m/dtk) jadi langkah cocok dengan world.
## Root motion dinolkan di GLB; badan digerakkan fisika CharacterBody3D.

const SPEED := 4.8 # jog
const SPRINT_SPEED := 7.4
const WALK_ANIM_SPEED := 0.98
const JOG_ANIM_SPEED := 5.36
const RUN_ANIM_SPEED := 8.25
const JUMP_VELOCITY := 7.5
const GRAVITY := 22.0
const CAM_DIST_DEFAULT := 5.4
const CAM_DIST_MIN := 2.6
const CAM_DIST_MAX := 7.5
const CAM_SHOULDER := 0.55 # offset bahu kanan ala Genshin
const CAM_PIVOT_H := 1.55

var touch_move := Vector2.ZERO
var touch_jump := false
var stamina := 100.0
var in_water := false

var _cam_yaw := 0.0
var _cam_pitch := -0.10
var _cam_dist := CAM_DIST_DEFAULT
var _cam_pos := Vector3.ZERO
var _cam_init := false
var _camera: Camera3D
var _visual: Node3D
var _time := 0.0
var _squash := 0.0
var _was_on_floor := true
var _prev_vy := 0.0
var _anim: AnimationPlayer
var _state := "idle"
var _land_time := 0.0
var _coyote := 0.0
var _jump_buffer := 0.0


func _ready() -> void:
	_camera = get_node_or_null("Camera3D")
	_visual = get_node_or_null("Visual")
	if _visual:
		_anim = _visual.find_child("AnimationPlayer", true, false) as AnimationPlayer
	if _anim:
		for anim_name in _anim.get_animation_list():
			var a := _anim.get_animation(anim_name)
			var looping := anim_name in ["idle", "walk", "jog", "run", "jump_loop"] \
				or anim_name.ends_with("idle") or anim_name.ends_with("walk") \
				or anim_name.ends_with("jog") or anim_name.ends_with("run")
			a.loop_mode = Animation.LOOP_LINEAR if looping else Animation.LOOP_NONE
		_set_state("idle")
	if DisplayServer.is_touchscreen_available():
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	else:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		_cam_yaw -= event.relative.x * 0.004
		_cam_pitch = clampf(_cam_pitch - event.relative.y * 0.004, -1.0, 0.5)
	elif event is InputEventScreenDrag:
		_cam_yaw -= event.relative.x * 0.006
		_cam_pitch = clampf(_cam_pitch - event.relative.y * 0.006, -1.0, 0.5)
	elif event is InputEventMagnifyGesture:
		_cam_dist = clampf(_cam_dist / event.factor, CAM_DIST_MIN, CAM_DIST_MAX)
	elif event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP:
			_cam_dist = clampf(_cam_dist - 0.45, CAM_DIST_MIN, CAM_DIST_MAX)
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_cam_dist = clampf(_cam_dist + 0.45, CAM_DIST_MIN, CAM_DIST_MAX)
		elif Input.mouse_mode != Input.MOUSE_MODE_CAPTURED \
				and not DisplayServer.is_touchscreen_available():
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif event.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE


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
	# Input analog kecil (sentuh) = jalan pelan ala Genshin.
	speed *= clampf(direction.length(), 0.0, 1.0) if direction.length() < 0.92 else 1.0
	if in_water:
		speed *= 0.45
	var accel := 26.0 if is_on_floor() else 9.0
	if direction.length() > 0.05:
		velocity.x = move_toward(velocity.x, direction.x * speed, accel * delta)
		velocity.z = move_toward(velocity.z, direction.z * speed, accel * delta)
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
	for i in get_slide_collision_count():
		var col := get_slide_collision(i)
		var body := col.get_collider()
		if body is RigidBody3D:
			var push := -col.get_normal()
			push.y = 0.0
			if push.length() > 0.1:
				(body as RigidBody3D).apply_central_impulse(push.normalized() * 2.6)

	_time += delta
	var h_speed := Vector2(velocity.x, velocity.z).length()
	var grounded := is_on_floor()
	if grounded and not _was_on_floor and _prev_vy < -2.5:
		_squash = clampf(-_prev_vy * 0.03, 0.1, 0.26)
		_land_time = 0.30
		_set_state("jump_land")
	_was_on_floor = grounded
	_prev_vy = velocity.y
	_squash = move_toward(_squash, 0.0, delta * 1.8)
	_land_time = maxf(0.0, _land_time - delta)

	# State machine animasi full body berdasarkan kecepatan nyata.
	if _anim:
		if not grounded:
			if velocity.y > 1.2:
				if _state != "jump_start":
					_set_state("jump_start")
			elif _state != "jump_loop":
				_set_state("jump_loop")
		elif _land_time > 0.0:
			pass
		elif h_speed < 0.35:
			if _state != "idle":
				_set_state("idle")
			_anim.speed_scale = 1.0
		elif h_speed < 2.7:
			if _state != "walk":
				_set_state("walk")
			_anim.speed_scale = clampf(h_speed / WALK_ANIM_SPEED, 0.6, 2.8)
		elif h_speed < 5.9:
			if _state != "jog":
				_set_state("jog")
			_anim.speed_scale = clampf(h_speed / JOG_ANIM_SPEED, 0.55, 1.25)
		else:
			if _state != "run":
				_set_state("run")
			_anim.speed_scale = clampf(h_speed / RUN_ANIM_SPEED, 0.65, 1.2)
	if _visual:
		_visual.scale = Vector3(1.0 + _squash * 0.55, 1.0 - _squash, 1.0 + _squash * 0.55)
		var lean := clampf(h_speed / SPRINT_SPEED, 0.0, 1.0) * 0.07 if grounded else clampf(-velocity.y * 0.012, -0.08, 0.14)
		_visual.rotation.x = lerpf(_visual.rotation.x, lean, delta * 7.0)
		_visual.rotation.z = lerpf(_visual.rotation.z, 0.0, delta * 7.0)

	_update_camera(delta)


func _update_camera(delta: float) -> void:
	if not _camera:
		return
	var pivot := global_position + Vector3.UP * CAM_PIVOT_H
	var back := Vector3(sin(_cam_yaw) * cos(_cam_pitch), -sin(_cam_pitch), cos(_cam_yaw) * cos(_cam_pitch))
	var right := Vector3(cos(_cam_yaw), 0.0, -sin(_cam_yaw))
	var desired := pivot + back * _cam_dist + right * CAM_SHOULDER + Vector3.UP * 0.35
	# Spring arm manual: raycast pivot -> kamera, jangan tembus pohon/rumah.
	var space := get_world_3d().direct_space_state
	var hit := {}
	if space:
		var query := PhysicsRayQueryParameters3D.create(pivot, desired)
		query.exclude = [get_rid()]
		hit = space.intersect_ray(query)
	if not hit.is_empty():
		var hit_pos: Vector3 = hit["position"]
		var d := pivot.distance_to(hit_pos)
		desired = pivot + (desired - pivot).normalized() * maxf(d - 0.25, 0.6)
	if not _cam_init:
		_cam_pos = desired
		_cam_init = true
	else:
		# Smoothing follow ala Genshin (cepat mendekat, tidak kaku).
		var w := 1.0 - exp(-delta * 14.0)
		_cam_pos = _cam_pos.lerp(desired, w)
	_camera.global_position = _cam_pos
	_camera.look_at(pivot + right * CAM_SHOULDER * 0.6, Vector3.UP)


func _play(anim_name: String, blend: float) -> void:
	if not _anim:
		return
	for candidate in _anim.get_animation_list():
		if candidate == anim_name or candidate.ends_with("/" + anim_name) or candidate.ends_with(anim_name):
			_anim.play(candidate, blend)
			return


func _set_state(next: String) -> void:
	_state = next
	match next:
		"idle":
			_play("idle", 0.25)
			if _anim:
				_anim.speed_scale = 1.0
		"walk":
			_play("walk", 0.20)
		"jog":
			_play("jog", 0.20)
		"run":
			_play("run", 0.18)
		"jump_start":
			_play("jump_start", 0.08)
			if _anim:
				_anim.speed_scale = 2.1
		"jump_loop":
			_play("jump_loop", 0.14)
			if _anim:
				_anim.speed_scale = 1.0
		"jump_land":
			_play("jump_land", 0.07)
			if _anim:
				_anim.speed_scale = 2.4
