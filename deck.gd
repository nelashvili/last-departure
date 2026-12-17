extends Node3D

const DARK = "19232f"
const STEEL = "485867"
const IVORY = "b8c1bd"
const AMBER = "f58a32"
const ICE = "74eaff"
const START = Vector3(0,0.02,9)
var player = CharacterBody3D.new()
var camera = Camera3D.new()
var suit = Node3D.new()
var legs = []
var targets = []
var materials = {}
var score = 0
var dash = 0.0
var cooldown = 0.0
var shot = 0.0
var phase = 0.0
var time = 0.0
var yaw = 0.0
var pitch = -0.09
var direction = Vector3.FORWARD
var hud = Control.new()
var muzzle = Marker3D.new()
var flash = 0.0
var paused = false

func material(hex, glow):
	var key = hex + str(glow)
	if not materials.has(key):
		var m = StandardMaterial3D.new()
		m.albedo_color = Color(hex)
		m.metallic = 0.35
		m.roughness = 0.43
		if glow:
			m.emission_enabled = true
			m.emission = Color(hex)
			m.emission_energy_multiplier = glow
		materials[key] = m
	return materials[key]

func part(parent, pos, size, hex, glow=0.0, round_shape=false):
	var node = MeshInstance3D.new()
	node.mesh = SphereMesh.new() if round_shape else BoxMesh.new()
	node.scale = size
	node.position = pos
	node.material_override = material(hex,glow)
	parent.add_child(node)
	return node

func collider(parent, pos, size):
	var c = CollisionShape3D.new()
	c.shape = BoxShape3D.new()
	c.shape.size = size
	c.position = pos
	parent.add_child(c)

func solid(pos,size,hex):
	var body = StaticBody3D.new()
	add_child(body)
	body.position = pos
	collider(body,Vector3.ZERO,size)
	part(body,Vector3.ZERO,size,hex)
	return body

func lamp(pos,color,energy,radius):
	var light = OmniLight3D.new()
	light.position = pos
	light.light_color = Color(color)
	light.light_energy = energy
	light.omni_range = radius
	add_child(light)

func build_deck():
	var world = WorldEnvironment.new()
	var env = Environment.new()
	world.environment = env
	env.background_mode = Environment.BG_SKY
	env.sky = Sky.new()
	var sky_mat = ShaderMaterial.new()
	sky_mat.shader = load("res://orbit.gdshader")
	env.sky.sky_material = sky_mat
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("adc9eb")
	env.ambient_light_energy = .48
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.glow_enabled = true
	env.glow_intensity = 1.15
	add_child(world)
	var sun = DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-38,149,0)
	sun.light_color = Color("c7edff")
	sun.light_energy = 1.65
	sun.shadow_enabled = true
	add_child(sun)
	solid(Vector3(0,-.21,0),Vector3(26,.4,32),DARK)
	for i in range(-4,5):
		for j in range(-5,6):
			part(self,Vector3(i*3,-.04,j*3),Vector3(2.96,.08,2.96),"34424e" if (i+j)%2 else "303c48")
			for s in [-1,1]:
				part(self,Vector3(i*3+s*1.27,.002,j*3+1.3),Vector3(.23,.008,.054),DARK)
	solid(Vector3(0,4,16),Vector3(26,8,.5),DARK)
	solid(Vector3(0,8,0),Vector3(26,.5,32),DARK)
	var glass = StaticBody3D.new()
	add_child(glass)
	collider(glass,Vector3(0,4,-15.8),Vector3(26,8,.3))
	solid(Vector3(0,.42,-15.6),Vector3(26,.84,.7),STEEL)
	for s in [-1,1]:
		solid(Vector3(s*13,4,0),Vector3(.5,8,32),STEEL)
		for x in [2.5,9.5]:
			part(self,Vector3(s*x,.01,0),Vector3(.07,.012,31),AMBER)
		for j in range(-3,4):
			var z = j*4.5
			solid(Vector3(s*12.1,4,z),Vector3(1,8,1),DARK)
			part(self,Vector3(s*11.54,3,z),Vector3(.16,4,.17),ICE,4)
			part(self,Vector3(s*10.4,6.2,z),Vector3(5,.9,1),STEEL).rotation.z = s*.75
			part(self,Vector3(s*7,7.2,z),Vector3(5,.28,.52),IVORY,3)
			part(self,Vector3(s*4,.014,z),Vector3(.14,.02,2.6),ICE,2)
			part(self,Vector3(s*12.62,2.7,z+2.25),Vector3(.25,4,3.35),DARK)
			for h in range(5):
				part(self,Vector3(s*12.42,1+h*.42,z+2.25),Vector3(.2,.12,3),STEEL)
			if j%2 == 0:
				lamp(Vector3(s*9,4,z),ICE,3,9)
		for j in range(24):
			part(self,Vector3(s*2.75,.01,12-j),Vector3(.29,.014,.12),AMBER).rotation.y = s*.5
		for x in [6,11]:
			part(self,Vector3(s*x,4,-15.5),Vector3(.48,8,.7),DARK).rotation.z = s*.18
		part(self,Vector3(s*3,7.45,0),Vector3(.5,.45,32),STEEL)
	for z in [-14,-7,0,7,14]:
		part(self,Vector3(0,7.6,z),Vector3(26,.6,.65),STEEL)
		part(self,Vector3(0,7.26,z),Vector3(4,.08,.25),ICE,4)
		lamp(Vector3(0,5,z),"d5ecff",2.2,9)
	for pos in [Vector3(-5,0,4),Vector3(6,0,1),Vector3(-8,0,-6),Vector3(3,0,-9),Vector3(8,0,10),Vector3(-9,0,11)]:
		var crate = solid(pos+Vector3.UP*.75,Vector3(2.5,1.5,1.8),STEEL)
		for s in [-1,1]:
			part(crate,Vector3(s*.98,0,0),Vector3(.22,1.57,1.89),DARK)
			part(crate,Vector3(0,.38,s*.91),Vector3(1.7,.12,.04),AMBER,1)
			part(crate,Vector3(0,-.08,s*.91),Vector3(1.42,.51,.04),DARK)
		lamp(pos+Vector3(0,1.9,1),AMBER,1.8,4)

func build_player():
	add_child(player)
	player.collision_layer = 2
	collider(player,Vector3(0,.94,0),Vector3(.62,1.88,.58))
	player.add_child(suit)
	part(suit,Vector3(0,1.19,0),Vector3(.59,.66,.38),DARK)
	part(suit,Vector3(0,1.36,0),Vector3(.66,.32,.43),"787e78")
	part(suit,Vector3(0,1.58,0),Vector3(.51,.13,.44),"a33719")
	part(suit,Vector3(0,1.79,0),Vector3(.46,.46,.48),IVORY,0,true)
	part(suit,Vector3(0,1.77,0),Vector3(.475,.18,.49),DARK,0,true)
	part(suit,Vector3(0,1.25,.25),Vector3(.46,.56,.18),"29323a")
	part(suit,Vector3(0,1.26,.35),Vector3(.32,.4,.055),STEEL)
	for i in 3:
		part(suit,Vector3(0,1.36-i*.075,.39),Vector3(.2,.027,.02),ICE,3)
	part(suit,Vector3(-.27,1.14,.29),Vector3(.16,.9,.06),"a33719").rotation.z = -.14
	for s in [-1,1]:
		var leg = Node3D.new()
		suit.add_child(leg)
		legs.append(leg)
		leg.position = Vector3(.165*s,.9,0)
		part(leg,Vector3(0,-.21,0),Vector3(.26,.4,.32),"38404a")
		part(leg,Vector3(0,-.60,0),Vector3(.235,.38,.28),DARK)
		part(leg,Vector3(0,-.83,-.055),Vector3(.26,.14,.39),"141b21")
		part(leg,Vector3(0,-.54,0),Vector3(.25,.12,.31),STEEL)
		part(suit,Vector3(.38*s,1.31,-.09),Vector3(.22,.39,.24),DARK).rotation.x = .5
		part(suit,Vector3(.39*s,1.455,0),Vector3(.28,.24,.37),IVORY if s==1 else "bc5326")
		part(suit,Vector3(.35*s,1.22,-.36),Vector3(.19,.2,.5),STEEL).rotation.x = .22
		part(suit,Vector3(.24*s,.91,0),Vector3(.22,.17,.44),"594137")
	part(suit,Vector3(.34,1.31,-.75),Vector3(.15,.19,.65),DARK)
	muzzle.position = Vector3(.34,1.31,-1.1)
	suit.add_child(muzzle)
	add_child(camera)
	camera.near = .045

func spawn_target(pos):
	var t = StaticBody3D.new()
	add_child(t)
	t.position = pos
	t.set_meta("origin",pos)
	targets.append(t)
	collider(t,Vector3.ZERO,Vector3(1.28,1.12,.98))
	part(t,Vector3.ZERO,Vector3(1.15,.52,.94),DARK,0,true)
	for s in [-1,1]:
		part(t,Vector3(s*.57,0,0),Vector3(.22,.66,.66),IVORY)
		part(t,Vector3(s*.57,-.36,0),Vector3(.18,.08,.42),ICE,4)
		part(t,Vector3(0,0,s*.41),Vector3(.65,.32,.26),"ff5023",4,true)
		part(t,Vector3(0,0,s*.54),Vector3(.31,.15,.05),"ffda92",5,true)

func reset():
	for t in targets:
		t.collision_layer = 0
		t.queue_free()
	targets.clear()
	for p in [Vector3(.85,1.55,0),Vector3(-4,2,-4),Vector3(5,2.4,-6),Vector3(-7,2.6,-12),Vector3(1,1.7,-13)]:
		spawn_target(p)
	score = 0
	player.position = START
	player.velocity = Vector3.ZERO
	yaw = 0
	pitch = -.09
	dash = 0
	cooldown = 0
	shot = 0
	flash = 0
	Engine.time_scale = 1
	move_camera()

func _ready():
	var bindings = {"forward":KEY_W,"back":KEY_S,"left":KEY_A,"right":KEY_D}
	for k in bindings:
		InputMap.add_action(k)
		var event = InputEventKey.new()
		event.physical_keycode = bindings[k]
		InputMap.action_add_event(k,event)
	build_deck()
	build_player()
	var canvas = CanvasLayer.new()
	add_child(canvas)
	canvas.add_child(hud)
	hud.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	hud.draw.connect(draw_hud)
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	reset()

func dodge():
	if cooldown <= 0:
		dash = .19
		cooldown = .85
		var v = player.velocity.slide(Vector3.UP)
		direction = v.normalized() if v.length() > .2 else -player.basis.z

func toggle_focus():
	Engine.time_scale = .28 if Engine.time_scale == 1 else 1.0

func _input(event):
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_ESCAPE:
			paused = not paused
			Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if paused else Input.MOUSE_MODE_CAPTURED
			hud.queue_redraw()
		if paused: return
		match event.keycode:
			KEY_SPACE: dodge()
			KEY_Q: toggle_focus()
			KEY_R: reset()
	if paused: return
	if event is InputEventMouseMotion:
		yaw -= event.relative.x*.0025
		pitch = clamp(pitch-event.relative.y*.0025,-1.05,.78)
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		fire()

func ray(a,b):
	return get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(a,b,1))

func move_camera():
	player.rotation.y = yaw
	camera.rotation = Vector3(pitch,yaw,0)
	var anchor = player.position+Vector3.UP*1.63
	var aim = Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT)
	camera.fov = 48 if aim else 67
	var goal = anchor+camera.basis*Vector3(.85,.43,1.65 if aim else 3.65)
	var wall = ray(anchor,goal)
	camera.position = goal if wall.is_empty() else wall.position+wall.normal*.18

func fire():
	if shot > 0 or paused: return
	shot = .18
	var origin = camera.position
	var end = origin-camera.basis.z*65
	var hit = ray(origin,end)
	if hit: end = hit.position
	var start = muzzle.global_position
	var block = ray(start,end+(end-start).normalized()*.05)
	if block:
		hit = block
		end = hit.position
	if hit and hit.collider in targets:
		targets.erase(hit.collider)
		hit.collider.collision_layer = 0
		hit.collider.queue_free()
		score += 1
		flash = .16
	var beam = part(self,(start+end)*.5,Vector3(.035,.035,maxf(.01,start.distance_to(end))),ICE,7)
	if start.distance_to(end) > .01: beam.look_at(end)
	get_tree().create_timer(.075).timeout.connect(beam.queue_free)

func _physics_process(dt):
	if paused: return
	time += dt
	shot -= dt
	flash -= dt
	cooldown -= dt
	dash -= dt
	var axis = Input.get_vector("left","right","forward","back")
	var speed = 7.5 if Input.is_key_pressed(KEY_SHIFT) else 4.25
	var v = player.basis*Vector3(axis.x,0,axis.y)*speed
	if dash > 0: v = direction*14
	player.velocity = v+Vector3.DOWN*3
	player.move_and_slide()
	phase += dt*speed*2.5
	for i in 2:
		legs[i].rotation.x = sin(phase+i*PI)*axis.length()*.54
	suit.position.y = -.24 if dash > 0 else abs(sin(phase))*.045*axis.length()
	suit.rotation.x = -.23 if dash > 0 else -.04*axis.length()
	for t in targets:
		var p = t.get_meta("origin")
		t.position = p+Vector3(.65*sin(time+p.z),.19*sin(time*2+p.x),0)
	move_camera()
	hud.queue_redraw()

func label_at(pos,txt,size,color):
	hud.draw_string(ThemeDB.fallback_font,pos,txt,HORIZONTAL_ALIGNMENT_LEFT,-1,size,Color(color))

func draw_hud():
	var mid = hud.size*.5
	var c = Color(AMBER if flash > 0 else "ffffff")
	for axis in [Vector2.UP,Vector2.DOWN,Vector2.LEFT,Vector2.RIGHT]:
		hud.draw_line(mid+axis*6,mid+axis*13,c,2)
	hud.draw_circle(mid,1.7,c)
	hud.draw_rect(Rect2(36,38,4,53),Color(ICE))
	label_at(Vector2(54,55),"VEYRA   /   07",15,ICE)
	label_at(Vector2(54,85),"FLIGHT DECK",24,"ffffff")
	label_at(Vector2(hud.size.x-210,63),"DRONES     %02d  /  05"%score,18,"ffffff")
	label_at(Vector2(40,hud.size.y-40),"WASD   Move      SHIFT   Sprint      SPACE   Dodge      LMB   Fire      RMB   Aim      Q   Focus      R   Reset      ESC   Pause",16,"ffffff")
	hud.draw_rect(Rect2(40,hud.size.y-76,150*clampf(1-cooldown/.85,0,1),4),Color(ICE))
	if Engine.time_scale < 1: label_at(Vector2(mid.x-42,66),"F O C U S",18,ICE)
	if score == 5: label_at(mid+Vector2(-130,70),"DECK CLEAR    /    R  Replay",20,ICE)
	if paused:
		hud.draw_rect(Rect2(Vector2.ZERO,hud.size),Color(0.01,.03,.06,.82))
		label_at(mid-Vector2(124,0),"PAUSED    /    ESC  Resume",20,"ffffff")
