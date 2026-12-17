extends SceneTree
func _initialize():
	call_deferred("capture")

func capture():
	var deck = load("res://deck.tscn").instantiate()
	root.add_child(deck)
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	for i in 18:
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("/tmp/veyra-deck.png")
	quit()
