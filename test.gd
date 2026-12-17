extends SceneTree
func _initialize():
	call_deferred("exercise")

func exercise():
	var scene = load("res://deck.tscn")
	if not scene:
		quit(1)
		return
	var deck = scene.instantiate()
	root.add_child(deck)
	await physics_frame
	assert(deck.targets.size() == 5)
	var start = deck.player.position
	Input.action_press("forward")
	for i in 30:
		await physics_frame
	Input.action_release("forward")
	assert(deck.player.position.z < start.z - 1)
	deck.dodge()
	assert(deck.dash > 0)
	deck.toggle_focus()
	assert(Engine.time_scale < 0.5)
	deck.reset()
	assert(deck.player.position == start and Engine.time_scale == 1.0)
	await physics_frame
	deck.camera.look_at(deck.targets[0].global_position)
	deck.fire()
	assert(deck.score == 1)
	deck.reset()
	assert(deck.score == 0 and deck.targets.size() == 5)
	print("PASS: movement, dodge, focus, reset, aimed hit")
	quit()
