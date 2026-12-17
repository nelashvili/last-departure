extends SceneTree
var cam = Camera3D.new()
var body = CharacterBody3D.new()
var capture = "--capture" in OS.get_cmdline_user_args()
var frame = 0
func _initialize():
	call_deferred("start")

func start():
	var doc = GLTFDocument.new()
	var state = GLTFState.new()
	if doc.append_from_file("res://Art/Deck.glb",state) != OK:
		quit(1)
		return
	var scene = doc.generate_scene(state)
	root.add_child(scene)
	for obj in scene.find_children("*","MeshInstance3D",true,false):
		obj.create_trimesh_collision()
	var world = WorldEnvironment.new()
	var env = Environment.new()
	world.environment = env
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color("0f1721")
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("b9cbe2")
	env.ambient_light_energy = .36
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.glow_enabled = true
	env.glow_intensity = .78
	env.ssao_enabled = true
	env.ssr_enabled = true
	env.fog_enabled = true
	env.fog_density = .008
	env.fog_light_color = Color("44546a")
	root.add_child(world)
	for z in range(-9,16,4):
		lamp(Vector3(0,3.84,-z-1),"c3eaff",4,6)
		for s in [-1,1]:
			lamp(Vector3(s*2.85,.85,.6-z),"ff782a",2.8,2.85)
	lamp(Vector3(0,3,-14.6),"ff9c65",2,4)
	root.add_child(body)
	var c = CollisionShape3D.new()
	c.shape = CapsuleShape3D.new()
	c.shape.radius = .3
	c.shape.height = 1.8
	c.position.y = .91
	body.add_child(c)
	body.add_child(cam)
	cam.position.y = 1.61
	cam.fov = 50
	cam.near = .045
	reset_view()
	if not capture:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
		root.window_input.connect(look)
	root.get_window().title = "Veyra  |  Airlock 07     •     WASD move    Shift sprint    R reset    Esc release"

func look(event):
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		body.rotation.y -= event.relative.x*.002
		cam.rotation.x = clamp(cam.rotation.x-event.relative.y*.002,-1.38,1.38)

func lamp(pos,col,power,radius):
	var l = OmniLight3D.new()
	l.position = pos
	l.light_color = Color(col)
	l.light_energy = power
	l.omni_range = radius
	root.add_child(l)

func reset_view():
	body.position = Vector3(.76,.03,4.8)
	body.rotation.y = .098
	cam.rotation.x = .043

func _physics_process(_dt):
	if not body.is_inside_tree(): return false
	frame += 1
	if capture and frame == 20:
		root.get_texture().get_image().save_png(ProjectSettings.globalize_path("res://Realtime.png"))
		print("View captured at ",body.position)
	if capture and frame > 20:
		body.velocity = Vector3(0,-2,-3)
		body.move_and_slide()
		if frame == 80:
			print("Walked to ",body.position)
			quit(0 if body.position.z < 2.5 and abs(body.position.y)<.2 else 1)
	if capture: return false
	if Input.is_key_pressed(KEY_ESCAPE): Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	if Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT): Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	if Input.is_key_pressed(KEY_R): reset_view()
	if Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var v = Vector3(float(Input.is_key_pressed(KEY_D))-float(Input.is_key_pressed(KEY_A)),0,float(Input.is_key_pressed(KEY_S))-float(Input.is_key_pressed(KEY_W)))
		body.velocity = body.basis*v.normalized()*(5 if Input.is_key_pressed(KEY_SHIFT) else 2.8)+Vector3.DOWN*2
		body.move_and_slide()
		if body.position.z > 8: body.position.z = 8
		if body.position.y < -1: reset_view()
	return false
