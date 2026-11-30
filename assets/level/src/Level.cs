using Godot;
using Godot.Collections;
using System;
using System.Collections.Immutable;
using System.Linq;
using SCG = System.Collections.Generic;

public partial class Level : Node2D
{

	Dictionary<Team, int> Scores;

	[Export] Dictionary<Team, Color> TeamColors = new Dictionary<Team, Color>();

	[Export] public int GoalScore = 3;

	[Export] public Array<Flag> Flags = new();
	private Dictionary<Flag, Vector2> _flagInitialPositions;
	[Export] public Array<FlagReturn> FlagReturns = new();

    [Export] public Array<RespawnPoint> RespawnPoints = new Array<RespawnPoint>();

	[Export] public Curve NegativeSpawnChanceByDistance = new Curve();

	[Export] float enemyRespawnTime = 10f;
    [Export] float playerRespawnTime = 10f;

    private RandomNumberGenerator _rng;

	private Array<Enemy> _enemies;
	private Array<Player> _players;

	private TileMapLayer _obstacles;
	private Array<Vector2I> _coverIndexes;
	private Array<Vector2> _coverPositions;
	private Array<Vector2> _coverOffsets = new Array<Vector2>()
	{
		new(.5f, .5f)
		//new(.25f, .25f), new(.75f, .25f),
		//new(.25f, .75f), new(.75f, .75f)
	};
	private RayCast2D _coverRaycast;

	private PackedScene _mainMenu;

	private ProgressBar _playerScore;
	private ProgressBar _enemyScore;

	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		_mainMenu = ResourceLoader.Load<PackedScene>("res://assets/menu/main_menu.tscn");

		_playerScore = GetNode<ProgressBar>("%PlayerBar");
        _enemyScore  = GetNode<ProgressBar>("%EnemyBar");

		_playerScore.Modulate = TeamColors[Team.PLAYER];
		_enemyScore.Modulate = TeamColors[Team.ENEMY];


        _rng = new RandomNumberGenerator();
		Scores = new Dictionary<Team, int>();
		_flagInitialPositions = new Dictionary<Flag, Vector2>();

		_obstacles = GetNode<TileMapLayer>("%Obstacles");
		_coverRaycast = GetNode<RayCast2D>("%CoverCast");
		_coverIndexes = new();
		var minMax = new Vector4(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
		var used_cells = _obstacles.GetUsedCells();

		foreach (var cell in used_cells)
		{
			if (cell.X < minMax.X)
			{
				minMax.X = cell.X;
			}
			if (cell.X > minMax.Z)
			{
				minMax.Z = cell.X;
			}
			if (cell.Y < minMax.Y)
			{
				minMax.Y = cell.Y;
			}
			if (cell.Y > minMax.W)
			{
				minMax.W = cell.Y;
			}
		}

		foreach (var cell in used_cells) 
		{
			for (var x = cell.X-1; x <= cell.X+1; x += 2)
			{
				for (var y = cell.Y-1; y <= cell.Y+1; y += 2)
				{
					// ignore points outside of the bounds
					if(!(x >= minMax.X && x <= minMax.Z && y >= minMax.Y && y <= minMax.W))
					{
						continue;
					}

					Vector2I index = new Vector2I(x, y);

                    // ignore walls
					if (used_cells.Contains(index))
					{
						continue;
					}

                    // do not double store
                    if (!_coverIndexes.Contains(index))
					{
						_coverIndexes.Add(index);
					}
				}
			}
		}

		//get the actual positions 
		_coverPositions = new();
        Vector2 tileSize = _obstacles.TileSet.TileSize;
		foreach(var i in _coverIndexes)
		{
			var top_left = tileSize * i;
            foreach (var offset in _coverOffsets)
			{
				var pos = top_left + offset * tileSize;
				_coverPositions.Add(pos);
			}
		}


		foreach(Flag f in Flags)
		{
			_flagInitialPositions.Add(f, f.GlobalPosition);
			f.OnFlagReturn += () => ResetFlag(f);
			f.OnFlagReturn += UpdateEnemyInfo;
			f.Modulate = TeamColors[f.team];
			f.OnFlagPickedUp += UpdateEnemyInfo;
			f.OnFlagDropped += UpdateEnemyInfo;

        }

		foreach(FlagReturn fr in FlagReturns)
		{
			fr.OnFlagScored += OnFlagScored;
		}

		Player[] playersInScene = GetTree().GetNodesInGroup("player_team").Where((node) => (node is Player)).OfType<Player>().ToArray();
        Enemy[] enemiesInScene = GetTree().GetNodesInGroup("enemy_team").Where((node) => (node is Enemy)).OfType<Enemy>().ToArray();

        foreach (Player p in playersInScene)
		{
			p.OnKilled += () => { 
				OnRespawnRequested(p);
				foreach(Enemy e in enemiesInScene)
				{
					e.HasKilledPlayer = true;
				}
				UpdateEnemyInfo(); 
				var respawnTimer = GetTree().CreateTimer(playerRespawnTime);
                respawnTimer.Timeout += () =>
                {
                    p.SpawnAt(GetRespawnPoint(Team.PLAYER).GlobalPosition);
                };
            };

			p.OnSpawn += () =>
			{
				UpdateEnemyInfo();
			};
		}

		foreach (Enemy e in enemiesInScene)
		{
			e.OnKilled += () =>
			{
				UpdateEnemyInfo();
				e.ForceAgentRecalc();
                e.SpawnAt(GetRespawnPoint(Team.ENEMY).GlobalPosition, enemyRespawnTime);
            };

			e.OnRequestFlagLocation += (team) =>
			{
				Vector2 pos = Flags.Where(f => f.team == team)
					.OrderBy(
						f => f.GlobalPosition.DistanceSquaredTo(e.GlobalPosition)
					).First().GlobalPosition;

                e.SeekArbitraryGlobalPos(
					pos
				);
			};

			e.RequestFlagLocationUpdate += () =>
			{
				Vector2 pos = Flags.Where(f => f.team == Team.ENEMY)
					.OrderBy(
						f => f.GlobalPosition.DistanceSquaredTo(e.GlobalPosition)
					).First().GlobalPosition;

				e.NearestEnemyFlagGlobalPos = pos;

			};

			e.OnRequestCoverLocation += () =>
			{
				var sortedPositions = _coverPositions.OrderBy(p => p.DistanceSquaredTo(e.GlobalPosition));
				foreach(var point in sortedPositions)
				{
					_coverRaycast.GlobalPosition = point;
					_coverRaycast.TargetPosition = _coverRaycast.ToLocal(e.LastKnownPlayerPosition);
					_coverRaycast.ForceRaycastUpdate();
					if (_coverRaycast.IsColliding())
					{
						e.SeekArbitraryGlobalPos(point);
						return;
					}
                }
			};

			e.OnRequestFlagStandLocation += (team) =>
			{
				e.SeekArbitraryGlobalPos(
					FlagReturns.Where(fr => fr.team == team)
					.OrderBy(
						fr => fr.GlobalPosition.DistanceSquaredTo(e.GlobalPosition)
					).First().GlobalPosition
				);
			};

			e.OnDamageTaken += (_) =>
			{
				e.LookAtPosition(_players.OrderBy(p => p.GlobalPosition.DistanceSquaredTo(e.GlobalPosition)).First().GlobalPosition, 0, true);
				UpdateEnemyInfo();
			};

			e.SeesPlayer += (pos) =>
			{
				foreach (var other in enemiesInScene.Where(item => item != e))
				{
					if(other.GetLastSeenPlayerCount() == 0)
					{
						other.LastKnownPlayerPosition = pos;
						other.WasPlayerAtLastPlayerPos = true;

                    }
				}
			};
		}

		_enemies = new Array<Enemy>(enemiesInScene);
        _players = new Array<Player>(playersInScene);

        ResetGame();

	}

    public override void _Process(double delta)
    {

        foreach (var e in _enemies)
        {
            var nearest = _enemies.Where(enemy => enemy != e).OrderBy(enemy => e.GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition)).FirstOrDefault();

			if(nearest == default(Enemy))
			{
				continue;
			}

            e.DistToAlly = e.GlobalPosition.DistanceTo(nearest.GlobalPosition);
            e.NearestAllyPos = nearest.GlobalPosition;

            var ws = (Node)((Node)e.GoapBridge.Get("agent")).Call("get_world_state");

            ws.Call("set_state", StateKeys.NEAR_ALLY, e.DistToAlly <= e.HowNearIsNear);

        }
    }


    public void ResetGame()
	{
		// reset scores
		Scores.Clear();
        Scores.Add(Team.PLAYER, 0);
        Scores.Add(Team.ENEMY, 0);

		// reset flags
		foreach(Flag f in Flags)
		{
			ResetFlag(f);
		}

		// reset players and enemies
		// TODO



    }

	public void OnFlagScored(int teamEnum, Flag scoredFlag)
	{
		if(teamEnum < 1 || teamEnum >= (int)Team.MAX)
		{
			GD.PushError($"teamEnum of value {teamEnum} is not a valid team when flag {scoredFlag.Name} was scored!");
			return;
		}

		// will be a non-NONE team
		Team scoredTeam = (Team)teamEnum;

		// make sure we know team 
		if(!Scores.ContainsKey(scoredTeam))
		{
			GD.PushError($"did not have tracked score for team {scoredTeam}");
		}

		// score
		Scores[scoredTeam] += 1;
		int newScore = Scores[scoredTeam];

		switch (scoredTeam)
		{
			case Team.PLAYER:
				_playerScore.Value += 100.0f / GoalScore;
				break;

			case Team.ENEMY:
				_enemyScore.Value += 100.0f / GoalScore;
				break;

			default:
				break;
		}

		// determine win
		if(newScore >= GoalScore)
		{
			TeamWon(scoredTeam);
		}
		// otherwise reset
		else
		{
			ResetFlag(scoredFlag);
		}
		
	}

	public void TeamWon(Team t)
	{
		GD.Print(t, " WON!");
		
		// pause tree
		var tree = GetTree();
        tree.Paused = true;

		var winColor = TeamColors[t];

		var overLayer = GetNode<CanvasLayer>("%GameOverLayer");
		var gameLayer = GetNode<CanvasLayer>("%GameLayer");
		var uiLayer = GetNode<CanvasLayer>("UILayer");
		var bgPanel = GetNode<Panel>("%GameOverBG");

		var winLose = GetNode<Label>("%YouWinOrLose");


		bgPanel.SelfModulate = winColor * new Color(.8f, .8f, .8f, 1);
		winLose.SelfModulate = winColor;
		winLose.Text = t switch
		{
			Team.PLAYER => "You Win!",
			Team.ENEMY => "You Lose!",
			_ => "ERR"
		};


		overLayer.Visible = true;
		gameLayer.Visible = false;
		uiLayer.Visible = false;
	}

	public void LoadMain()
	{
		GetTree().Paused = false;
		GetTree().ChangeSceneToPacked(_mainMenu);
	}

	public void ResetFlag(Flag f)
	{
		// drop
		if(f.BeingCarried && !f.Carrier.TryDrop(f))
		{
			GD.PushWarning("failed to have carrier drop flag! forcing drop, but carrier will believe it is carrying still.");
			f.Drop();
		}
		// set vel
        f.LinearVelocity = Vector2.Zero;
		// set pos
        f.GlobalPosition = _flagInitialPositions[f];
		f.InternalReset();
		ResetPhysicsInterpolation(); //no interpolation
		UpdateEnemyInfo(); // update the enemy
    }

    /// <summary>
    /// returns a random respawn point
    /// </summary>
    /// <param name="t"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public RespawnPoint GetRespawnPoint(Team t)
	{
		string teamString = t switch { Team.PLAYER => "player_team", Team.ENEMY => "enemy_team", _ => throw new ArgumentException("team is not valid") };
		var validPoints = RespawnPoints.Where((rp) => rp.IsInGroup(teamString));

		if(validPoints.Count() == 0)
		{
			throw new ArgumentException("no valid respawn points in group " + teamString);
        }

        var pArray = new Godot.Collections.Array<RespawnPoint>(validPoints.ToArray());

		// grab all other team
        Node2D[] oppositeTeamPlayers = (GetTree().GetNodesInGroup(teamString)).Where((obj) => obj is Player or Enemy).OfType<Node2D>().ToArray();
		float[] posWeights = new float[pArray.Count];

		// get weights
		for(int i = 0; i < pArray.Count; i++)
		{
			posWeights[i] = SpawnChanceFromPoints(pArray[i].GlobalPosition, oppositeTeamPlayers);
		}

		int index = (int)_rng.RandWeighted(posWeights);

        return validPoints.ElementAt(index);
		
	}

	public float SpawnChanceFromPoints(Vector2 loc, Node2D[] discouragePoints)
	{
		float spawnChance = 1;
		foreach(Vector2 pos in discouragePoints.Select((p) => p.GlobalPosition))
		{
			float dist = pos.DistanceTo(loc);
			float effect = NegativeSpawnChanceByDistance.Sample(dist);
            spawnChance -= effect;
		}
		return Mathf.Max(0, spawnChance);
	}

	public void OnRespawnRequested(Node2D caller)
	{
		// set caller invisible

		// wait

		// get spawn position

		// set caller to spawn position

		// make caller visible

		// tell caller it's respawned
	}


	// catch all function for setting state vars of enemies
	public void UpdateEnemyInfo()
	{

		foreach (Enemy e in _enemies)
		{
			e.DistanceToNearestPlayerFlag = Flags.Where(f => f.team == Team.PLAYER).OrderBy(f => f.GlobalPosition.DistanceSquaredTo(e.GlobalPosition)).FirstOrDefault().GlobalPosition.DistanceTo(e.GlobalPosition);
            e.DistanceToNearestEnemyFlag = Flags.Where(f => f.team == Team.ENEMY).OrderBy(f => f.GlobalPosition.DistanceSquaredTo(e.GlobalPosition)).FirstOrDefault().GlobalPosition.DistanceTo(e.GlobalPosition);


            var agent = (Node)e.GoapBridge.Get("agent");
			var ws = (Node)agent.Call("get_world_state");

			// are any of the flags we want available
			bool anyFlagAvail = !Flags.Where(f => f.team == Team.PLAYER).All(f => f.BeingCarried);
			GD.Print($"Enemy {e.Name} sees any flag avail: {anyFlagAvail}");

            ws.Call("set_state", StateKeys.FLAG_AVAIL, anyFlagAvail);

			// are we carrying a flag?
			bool hasAFlag = Flags.Where(f => f.team == Team.PLAYER).Any(f => f.Carrier == e);
            GD.Print($"Enemy {e.Name} sees having a flag: {hasAFlag}");
            ws.Call("set_state", StateKeys.HAS_FLAG, hasAFlag);

			// are all of our flags at home
			var AllFlagsAtHome = Flags.Where(f => f.team == Team.ENEMY).All(f => f.OnStand);
            ws.Call("set_state", StateKeys.FLAG_AT_HOME, AllFlagsAtHome);
			if (AllFlagsAtHome)
			{
				e.flagIsDisplaced = false;
			}

				

            // are any of our flags being carried
            bool playerHasFlag = Flags.Where(f => f.team == Team.ENEMY).Any(f => f.BeingCarried);
            GD.Print($"Enemy {e.Name} sees player(s) having flag: {playerHasFlag}");
			ws.Call("set_state", StateKeys.PLAYER_HAS_FLAG, playerHasFlag);

			var knowsFlagLoc = AllFlagsAtHome || (!AllFlagsAtHome && !playerHasFlag);
			e.knowsFlagLoc = knowsFlagLoc;
			if (knowsFlagLoc && e.GetLastSeenPlayerCount() == 0 && !e.WasPlayerAtLastPlayerPos)
			{
				e.LastKnownPlayerPosition = e.NearestEnemyFlagGlobalPos;
				e.WasPlayerAtLastPlayerPos = true;
			}

            // can we see a player right now
            ws.Call("set_state", StateKeys.FOUND_PLAYER, e.LastSensedPlayers.Count > 0);

			// are we healthy?
			if (e.HealthPercent <= .666f)
			{
                ws.Call("set_state", StateKeys.IS_HEALTHY, false);
            }
			else if (e.HealthPercent >= .9f)
			{
                ws.Call("set_state", StateKeys.IS_HEALTHY, true);
            }

			// are we winning?
			ws.Call("set_state", StateKeys.IS_WINNING, Scores[Team.ENEMY] > Scores[Team.PLAYER]);


			// is player alive?
			ws.Call("set_state", StateKeys.PLAYER_ALIVE, _players.Any(p => p.Alive));
        }
	}


}
         