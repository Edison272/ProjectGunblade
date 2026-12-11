using System;
using System.Collections;
using System.Collections.Generic;
using GameAI.Factions;
using Unity.VisualScripting;
using UnityEngine;

using Random = UnityEngine.Random;

/// <summary>
/// A Behavior Controller keeps track of the AI for one character
/// 
/// </summary>
[Serializable]
public class BehaviorController
{
    // Faction Information
    public Squad FactionSquad {get; private set;} // which squad this char is assigned to
    public FactionData FactionData => FactionSquad != null ? FactionSquad.Faction : null;
    

    // public CommandMode command;
    // public TargetType favorite_target = TargetType.Closest;
    
    [SerializeField] public readonly Character ThisCharacter;

    [Header("Actions")]
    protected float aggro_time = 3f; // do an attack or something
    protected float rest_time = 1f; // don't attack
    protected float curr_time; // time buffer
    protected bool is_acting = true;
    // BehaviorModule current_module;

    [Header("Positioning")]
    public float base_engage_dist = 100f;
    public Vector2 anchor_position; // the general point which the operator hovers around
    public Vector2 move_to_pos; // the resulting position the bot aims to move to
    private Vector2Int prev_tile_pos;

    [Header("Evaluation")]
    public int EvaluationRadius = 20;

    // pathfinding stuff
    public readonly PathfinderModule Pathfinder;
    public Vector2Int TargetMovePos;
    public bool _pathSet = false;

    // aiming stuff
    public Vector2 TargetAimPos;
    public float AimRecovery;

    // finding targets
    public Character TargetChar;

    [Header("Behaviors")]
    public float Aggression = 0.75f; // moves in closer to attack

#region Initializers
    public BehaviorController(Character c)
    {
        ThisCharacter = c;
        // anchor_position = c.GetPosition();
        // AddBehavior(CommandMode.Hold).AddBehavior(CommandMode.Follow).AddBehavior(CommandMode.Engage);
        // SetCommand(CommandMode.Hold);
        Pathfinder = new PathfinderModule(this);

        TargetMovePos = Vector2Int.FloorToInt(ThisCharacter.Position);        
    }

    public BehaviorController SetSquad(Squad newFaction)
    {
        FactionSquad = newFaction;
        
        return this;
    }
#endregion

#region External Events

#endregion

#region Update
    public virtual void UpdateAI()
    {   
        // Evaluate();
        // temporary place for target finding
        if (!TargetChar)
        {
            // bail out safely if this character has no squad (e.g. factionless,
            // or the squad was cleared on death). prevents a NullReferenceException.
            if (FactionSquad == null)
            {
                ThisCharacter.Aim(ThisCharacter.Position + Pathfinder.MoveDir);
                return;
            }
            bool targetAllies = false;
            TargetChar = FactionSquad.FindTarget(ThisCharacter, targetAllies, TargetType.Closest);
            ThisCharacter.Aim(ThisCharacter.Position + Pathfinder.MoveDir);
        }
        // temporary attack pattern
        else
        {
            
            TargetAimPos = TargetChar.Position;
            if ((TargetAimPos - ThisCharacter.Position).sqrMagnitude > Math.Pow(base_engage_dist, 2))
            {
                TargetChar = null;
                ThisCharacter.MainEnd();
                return;
            }

            float target_dist = GetEngagementRange() * Aggression;
            Vector2 target_vec = TargetChar.TilePosition - ThisCharacter.TilePosition;
            if (target_vec.sqrMagnitude > Mathf.Pow(target_dist, 2))
                TargetMovePos = Vector2Int.FloorToInt(ThisCharacter.TilePosition + target_vec.normalized * Mathf.Max(0, target_vec.magnitude-target_dist));
            
            ThisCharacter.Aim(TargetAimPos);
            if (curr_time <= 0)
            {
                curr_time += Time.fixedDeltaTime;
                if (curr_time >= 0)
                {
                    curr_time = aggro_time;
                    ThisCharacter.MainStart();
                }
                // reset if target if the target isn't a big threat (checks distance for now)
                // float threatScore = (TargetChar.Position - ThisCharacter.Position).magnitude / TargetChar.move_speed;
                // Debug.Log(ThisCharacter.Inventory.GetActiveSlotReadiness());
                //Debug.Log(ThisCharacter.Inventory.GetActiveSlotNeedsReset());
            }
            else
            {
                curr_time -= Time.fixedDeltaTime;
                if (curr_time <= 0)
                {
                    curr_time = -rest_time;
                    ThisCharacter.MainEnd();
                }
            }

            if (ThisCharacter.Inventory.GetActiveSlotNeedsReset())
            {
                ThisCharacter.characterRelay.Invoke(UsableEvent.ResetStart);
            }
        }


        if (!Pathfinder.IsPathing && TargetMovePos != ThisCharacter.TilePosition)
        {
            Pathfinder.FindPath(TargetMovePos);
        }

        Pathfinder.UpdatePathfinding();
    }



    /*
    VERY IMPORTANT - allows AI to choose what they are gonna do per frame
    */
    public void Evaluate()
    {
        float movementScore = -1;
        Vector2 movePos;
        float targetScore = -1;
        float utilityScore = -1;
        foreach(Vector2Int offsetVec in Directions2D.GetDirectionArray(EvaluationRadius, true))
        {
            TileProperties tileProp = MapManager.GetTileProperties(ThisCharacter.Position + offsetVec);
            if (tileProp == null)   
                continue;
            MapManager.DrawTile(Vector2Int.FloorToInt(tileProp.Position), Color.black, 0);

            // if ()
            // {
                
            // }
        }
        // if (movementScore > -1)
        // {
        //     Pathfinder.SetNewPath(movePos);
        // }
    }

    // determines the distance an AI should keep from their target, based on the action they're performing
    private float GetEngagementRange()
    {
        return ThisCharacter.Inventory.GetItemRange();
    }
    #endregion

    #region Actions
    public void SetTargetMovePos(Vector2 setPos)
    {
        Pathfinder.Reset();
        TargetMovePos = Vector2Int.FloorToInt(setPos);
    }


    #endregion


    #region Data Modification Functions
    public void SetActionTime(float a_time, float r_time, bool set_acting = false)
    {
        aggro_time = a_time;
        rest_time = r_time;
        is_acting = set_acting;
    }
    #endregion
}
