extends GoapGoal

#never do this
@onready var bridge = get_node("../../") as GoapBridge


# set desired state here
func _ready() -> void:
	desired_state = {StateKeys.PLAYER_ALIVE: false}

# returns if this goal is a valid action, aka when this activates
func is_valid() -> bool:
	if not _world_state:
		return false
	return (
		bridge.get_player_at_last_pos() &&
		 # if no flag avail and we don't have it our friend has it
		(!_world_state.get_state(StateKeys.FLAG_AVAIL, false)
			&& !_world_state.get_state(StateKeys.HAS_FLAG, false))
		);
	# return _world_state.get_state(StateKeys.KEY, false)

# get prio, or how important this goal is
func get_priority() -> int:
	return priority;

# what happens when this goal is achieved - should likely lower the prio
func on_goal_achieved() -> void:
	pass
	# example had the desired state set to FALSE here - to recur goal, probably
	# _world_state.set_state(StateKeys.KEY, false)
