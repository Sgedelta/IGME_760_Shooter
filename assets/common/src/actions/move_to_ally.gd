extends GoapAction

#never do this
@onready var bridge = get_node("../../") as GoapBridge

# Set effects and preconditions here
func _ready() -> void:
	effects = {StateKeys.NEAR_ALLY: true} 
	preconditions = {StateKeys.NEAR_ALLY: false}
	pass

# Called when goal is begun
func enter() -> void:
	bridge.go_to_ally()
	pass;

# Return true once the action is done, return false otherwise
func perform(_delta) -> bool:
	bridge.go_to_ally()
	return bridge.get_dist_to_ally() < bridge.get_how_close();

# the cost of taking this step
func get_cost(_blackboard) -> int:
	return 2;
