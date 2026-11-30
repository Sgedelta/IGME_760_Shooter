extends GoapGoal

#never do this
@onready var bridge = get_node("../../") as GoapBridge

# set desired state here
func _ready() -> void:
	desired_state = {StateKeys.NEAR_ALLY: true}

# returns if this goal is a valid action, aka when this activates
func is_valid() -> bool:
	
	return !_world_state.get_state(StateKeys.NEAR_ALLY, false);

# get prio, or how important this goal is
func get_priority() -> int:
	if (!_world_state.get_state(StateKeys.FLAG_AVAIL, true) 
		&& _world_state.get_state(StateKeys.HAS_FLAG, false)) :
		return priority;
	
	if not bridge.get_player_at_last_pos():
		return priority;
	
	if not _world_state.get_state(StateKeys.IS_WINNING):
		return priority * 2.0 / 3.0;
	
	return 0;

# what happens when this goal is achieved - should likely lower the prio
func on_goal_achieved() -> void:
	pass
	# example had the desired state set to FALSE here - to recur goal, probably
	# _world_state.set_state(StateKeys.KEY, false)
