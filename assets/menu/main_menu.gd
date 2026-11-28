extends Control


@export var packed_scene_A : PackedScene;
@export var packed_scene_B : PackedScene;
@export var packed_scene_C : PackedScene;
@export var packed_scene_D : PackedScene;

@export var form_link : String;


func load_scene(packed : PackedScene) -> void:
	get_tree().change_scene_to_packed(packed)
	pass


func button_load(index : int) -> void:
	var scene : PackedScene;
	match index:
		0:
			scene = packed_scene_A;
		1: 
			scene = packed_scene_B;
		2: 
			scene = packed_scene_C;
		3:
			scene = packed_scene_D;
		_:
			push_error("index ", index, " does not correlate to a packed scene");
			return;
	
	load_scene(scene);


func open_form():
	print("opening ", form_link)
	OS.shell_open(form_link);
