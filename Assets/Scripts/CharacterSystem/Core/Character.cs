using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

using GameAI.Factions;
using Unity.Mathematics;
using AttackSystem;
public class Character : MonoBehaviour, IMovement, IHealth, IAttackable
{
    [SerializeField] private CharacterSO base_data;
    [field: SerializeField] public CharacterStats StatSheet {get; private set;}
    public string Name => base_data.CharacterName;
    [field: SerializeField] public AnatomyComponent Anatomy {get; private set;}
    public Animator animator;

    [field: Header("Movement")]
    [field: SerializeField] public MovementComponent Movement {get; private set;}
    public Rigidbody2D EntityRB {get; private set;}
    public Vector2 Position => EntityRB.position; // a more compact way of accessing player position
    public Vector2Int TilePosition => Vector2Int.FloorToInt(Position);
    public TileProperties CurrentTile; // reference to tile properties, which includes position, but also other cool goodies

    [field: Header("Health Stuff")]
    [field: SerializeField] public HealthComponent Health {get; private set;}
    public bool is_alive => Health.is_alive;
    // Aiming
    public Vector2 TargetAimPos {get; private set;} = Vector2.zero;
    private Quaternion _currAimRot; // save the current quaternion rotation
    public Vector2 OffsetVec {get; private set;} = Vector2.zero;
    public Vector2 AimPosition {get; private set;} = Vector2.zero;
    public float AimStrengthScale = 1;
    public float AimStrength => base_data.AimStrength * AimStrengthScale;

    [field: Header("Inventory")]
    public InventoryComponent Inventory;

    [field: Header("InteractEventables")]
    List<Collider2D> interactEventables_in_range = new List<Collider2D>();
    public float interactEvention_range = 1;

    [field: Header("Detection")]
    // [SerializeField] CircleCollider2D range_collider;
    // ContactPoint2D[] things_in_range;
    public float curr_range {get; private set;}
    public float base_range => base_data.range;
    public float close_range => base_data.close_range;
    // [field: Header("AI")]
    [field: SerializeField] public int FactionID {get; private set;} = FactionManager.NoFactionID; // string tags. be careful
    [SerializeField] public bool isAIActive = true;
    [SerializeField] public BehaviorController _behaviorController;   
    public FactionData CharacterFaction => _behaviorController.FactionData;
    public Squad CharacterSquad => _behaviorController.FactionSquad;

    [field: Header("InspectionUI")]
    public Transform HealthbarLocation;
    public GameObject SelectionHighlights;

    [field: Header("Character Control")]
    private bool MainInputActive;
    private bool AltInputActive;
    public InputEventRelay characterRelay {get; private set;} // the internal relay used by the character
    private InputEventRelay controllerRelay; // reference to the input thing controlling this guy
    public static readonly LayerMask find_character_mask; // keep this here for now

    [field: Header("Abilities")]


    #region initalizers
    // Initialize op if it's a prefab that's placed on the scene, and has 
    public void Awake()
    {
        // setup relay
        characterRelay = new InputEventRelay(
            new (Enum, Type)[] {
                (GlobalEvent.Update, typeof(Action)),

                (CharacterEvent.MoveStart, typeof(Action<Vector2>)),
                (CharacterEvent.MoveEnd, typeof(Action)),

                (CharacterEvent.MainStart, typeof(Action)), 
                (CharacterEvent.MainUpdate, typeof(Action)), 
                (CharacterEvent.MainEnd, typeof(Action)), 
                (CharacterEvent.AltStart, typeof(Action)), 
                (CharacterEvent.AltUpdate, typeof(Action)), 
                (CharacterEvent.AltEnd, typeof(Action)), 

                (CharacterEvent.LookPos, typeof(Action<Vector2>)), 
                (CharacterEvent.Interact, typeof(Action)), 
                (UsableEvent.ResetStart, typeof(Action)), 

                (CharacterEvent.CycleMain, typeof(Action)),
                (CharacterEvent.CycleAlt, typeof(Action)),
                (CharacterEvent.CycleEquip1, typeof(Action)),
                (CharacterEvent.CycleEquip2, typeof(Action)),
                (CharacterEvent.Equipment1Activate, typeof(Action)),
                (CharacterEvent.Equipment2Activate, typeof(Action)),

                (CharacterEvent.DamageTaken, typeof(Action<int>)), 
            }
        );
        EntityRB = GetComponent<Rigidbody2D>();
        if (base_data)
            StatSheet = new CharacterStats();
        else
            StatSheet = new CharacterStats();
        // setup movement
        Movement = new MovementComponent(base_data.Movement, EntityRB);
        // setup health
        Health = new HealthComponent(base_data.Health);
        // setup VFX & Body parts
        Anatomy.Setup(EntityRB, animator);
        // setup unventory (must be done after anatomy)
        Inventory = new InventoryComponent(base_data, this);
        // // setup AI
        _behaviorController = new BehaviorController(this);
    }
    void Start()
    {
        SetFaction(FactionID);
        EntityHealthBars.AddHealthBar(HealthbarLocation, Health);
        GetReady();
    }

    // make sure the operator LOOKS ready
    public void GetReady()
    {        
        // Re-evaluate which items are equipped and which input events they receive.
        Inventory.RefreshEquipState();
        Anatomy.IdlePosition();
        TargetAimPos = Position;
        AimPosition = Position;
    }
    public virtual void ResetEventData()
    {
        
    }

    // used to instantiate the character for the first time or during runtime
    public Character NewCharacter(Vector3 position, int FactionID, CharacterSO newBaseData)
    {
        // pull the ol' switcheroo inside the prefab
        var old_base = base_data;
        base_data = newBaseData;
        Character new_char = Instantiate(this.gameObject, position, quaternion.identity).GetComponent<Character>();
        // un switcheroo
        base_data = old_base;
        new_char.FactionID = FactionID;
        new_char.base_data = newBaseData;
        return new_char;
    }

    #endregion

    #region Player Input

    // link a player or ai controller to this character
    public void LinkController(InputEventRelay inputRelay)
    {
        //unsubscribe from old user if they exist
        if (controllerRelay != null) {
            controllerRelay.DisconnectEvent(CharacterEvent.MoveStart, (Action<Vector2>)StartMove);
            controllerRelay.DisconnectEvent(CharacterEvent.MoveEnd, (Action)StopMove);

            controllerRelay.DisconnectEvent(CharacterEvent.MainStart, (Action)MainStart);
            controllerRelay.DisconnectEvent(CharacterEvent.MainEnd, (Action)MainEnd);
            controllerRelay.DisconnectEvent(CharacterEvent.AltStart, (Action)AltStart);
            controllerRelay.DisconnectEvent(CharacterEvent.AltEnd, (Action)AltEnd);

            controllerRelay.DisconnectEvent(CharacterEvent.LookPos, (Action<Vector2>)Aim);
            controllerRelay.DisconnectEvent(CharacterEvent.Interact, (Action)Interact);
            controllerRelay.DisconnectEvent(UsableEvent.ResetStart, (Action)ResetActiveSlot);

            controllerRelay.DisconnectEvent(CharacterEvent.CycleMain, (Action)CycleMain);
            controllerRelay.DisconnectEvent(CharacterEvent.CycleAlt, (Action)CycleAlt);
            controllerRelay.DisconnectEvent(CharacterEvent.CycleEquip1, (Action)CycleEquipment1);
            controllerRelay.DisconnectEvent(CharacterEvent.CycleEquip2, (Action)CycleEquipment2);
            controllerRelay.DisconnectEvent(CharacterEvent.Equipment1Activate, (Action)ActivateEquipment1);
            controllerRelay.DisconnectEvent(CharacterEvent.Equipment2Activate, (Action)ActivateEquipment2);
        }
        // subscribe to old user events
        controllerRelay = inputRelay;
        if (controllerRelay != null) {
            controllerRelay.ConnectEvent(CharacterEvent.MoveStart, (Action<Vector2>)StartMove);
            controllerRelay.ConnectEvent(CharacterEvent.MoveEnd, StopMove);

            controllerRelay.ConnectEvent(CharacterEvent.MainStart, MainStart);
            controllerRelay.ConnectEvent(CharacterEvent.MainEnd, MainEnd);
            controllerRelay.ConnectEvent(CharacterEvent.AltStart, AltStart);
            controllerRelay.ConnectEvent(CharacterEvent.AltEnd, AltEnd);

            controllerRelay.ConnectEvent(CharacterEvent.LookPos, (Action<Vector2>)Aim);
            controllerRelay.ConnectEvent(CharacterEvent.Interact, Interact);
            controllerRelay.ConnectEvent(UsableEvent.ResetStart, ResetActiveSlot);

            controllerRelay.ConnectEvent(CharacterEvent.CycleMain, CycleMain);
            controllerRelay.ConnectEvent(CharacterEvent.CycleAlt, CycleAlt);
            controllerRelay.ConnectEvent(CharacterEvent.CycleEquip1, CycleEquipment1);
            controllerRelay.ConnectEvent(CharacterEvent.CycleEquip2, CycleEquipment2);
            controllerRelay.ConnectEvent(CharacterEvent.Equipment1Activate, ActivateEquipment1);
            controllerRelay.ConnectEvent(CharacterEvent.Equipment2Activate, ActivateEquipment2);
        }
    }

    #endregion

    #region Updates
    // Update is called once per frame
    protected virtual void Update()
    {
        // if (!IsInAction())
        // {
        //     return;
        // }
        if (MainInputActive)
            characterRelay.Invoke(CharacterEvent.MainUpdate);   
        if (AltInputActive)
            characterRelay.Invoke(CharacterEvent.AltUpdate);   

        // Update health
        Health.UpdateHealth();
        Movement.UpdateMovement();
        animator.SetBool("Moving", EntityRB.linearVelocity.sqrMagnitude > 0.1f);
        animator.speed = Movement.SpeedScale;

        // set switch item time duration
        Inventory.Update();

        // if (isAIActive && !target)
        // {
        //     if (!DestinationReached)
        //     {
        //         Look(MovePos);
        //     }
        //     // else
        //     // {
        //     //     Look(GetPosition() + SingleWeaponRestPosition);
        //     // }
        // }

        // update ui helpers
        //health_ui.UpdateHealthUI();

        // handling aim offset recovery        
        if (OffsetVec.sqrMagnitude > 0.000001)
            OffsetVec = Vector2.Lerp(OffsetVec, Vector2.zero, Time.deltaTime);
            if (OffsetVec.sqrMagnitude < 0.000001)
                OffsetVec = Vector2.zero;

        Vector2 aimDir = TargetAimPos - Position;
        Quaternion aim_rot = Quaternion.LookRotation(Vector3.forward, aimDir) * Quaternion.Euler(0, 0, 90f);
        _currAimRot = Quaternion.Lerp(_currAimRot, aim_rot, Time.deltaTime * AimStrength);
        float currAimDirMag = Mathf.Sqrt(Mathf.Lerp((AimPosition - Position).sqrMagnitude, aimDir.sqrMagnitude, Time.deltaTime * AimStrength));

        Vector2 currAimDir = _currAimRot * Vector2.right * currAimDirMag;
        AimPosition = Position + currAimDir;

        Anatomy.Look(aimDir);
        characterRelay.Invoke(CharacterEvent.LookPos, AimPosition + OffsetVec * currAimDirMag);

        Debug.DrawLine(Position, TargetAimPos, Color.black);
        Debug.DrawLine(Position, AimPosition + OffsetVec * currAimDirMag, Color.gray);

        // update vfx at the very end
        Anatomy.UpdateBodyVFX();
    }

    protected virtual void FixedUpdate()
    {
        // if (!IsInAction())
        // {
        //     return;
        // }


        // // Update AI
        if (isAIActive)
        {
            _behaviorController.UpdateAI();
        }

        Movement.FixedUpdateMovement();

        // update tile occupation on global map
        CurrentTile = MapManager.UpdateCharTilePos(CurrentTile, Position);

        if (!is_alive)
        {
            //OnDeath(this);
            isAIActive = false;
            if (CharacterSquad != null)
                CharacterSquad.RemoveMember(this);
            _behaviorController.SetSquad(null);
            Destroy(this.gameObject);
        }
    }

    protected virtual void LateUpdate()
    {

    }
    #endregion

    #region Aiming
    public void Aim(Vector2 lookPos)
    {
        TargetAimPos = lookPos;
    }
    public void StaggerAim(Vector2 normalDir, float scalar) // used to apply recoil, or offsets to the character's aim
    {
        OffsetVec += normalDir * scalar;
        // float magnitude = OffsetVec.magnitude;
        // if (magnitude > MaxOffsetMagnitude)
        // {
        //     OffsetVec = OffsetVec.normalized * MaxOffsetMagnitude;
        // }
    }
    #endregion

    #region  Inputs
    public void MainStart() {
        characterRelay.Invoke(CharacterEvent.MainStart);  
        MainInputActive = true;
        }
    public void MainEnd() {
        characterRelay.Invoke(CharacterEvent.MainEnd);  
        MainInputActive = false;
        }
    public void AltStart() {
        // A two-handed main weapon can be used with either mouse button.
        if (IsMainTwoHanded()) {MainStart(); return;}
        characterRelay.Invoke(CharacterEvent.AltStart);  
        AltInputActive = true;
        }
    public void AltEnd() {
        if (IsMainTwoHanded()) {MainEnd(); return;}
        characterRelay.Invoke(CharacterEvent.AltEnd);  
        AltInputActive = false;
        }

    /// <summary>
    /// Returns true when the currently selected main-hand item is two-handed.
    /// Two-handed main weapons block the alt hand and can be triggered by either mouse button.
    /// </summary>
    private bool IsMainTwoHanded()
    {
        Item main = Inventory?.GetSelected(InventoryGroup.MainHand);
        return main != null && main.ItemBaseData != null && main.ItemBaseData.TwoHanded;
    }
    #endregion

    #region Inventory
    /// <summary>
    /// Triggers the reset event on the currently equipped main-hand item (if any).
    /// This is the definitive interaction function for resetting/reloading the active slot.
    /// </summary>
    public void ResetActiveSlot()
    {
        characterRelay.Invoke(UsableEvent.ResetStart);   
    }
    /// <summary>
    /// Invokes the interact event and attempts to interact with any nearby interactable object.
    /// </summary>
    public void Interact()
    {
        characterRelay.Invoke(CharacterEvent.Interact);   
        IInteractable nearbyInteractable = FindInteractables();
        if (nearbyInteractable != null)
        {
            nearbyInteractable.Interact(this);
        }
    }

    #region Inventory Inputs
    /// Cycles the selected item in the main-hand group (left line of the cross UI).
    public void CycleMain() => Inventory.CycleGroup(InventoryGroup.MainHand);
    /// Cycles the selected item in the alt-hand group (right line of the cross UI).
    public void CycleAlt() => Inventory.CycleGroup(InventoryGroup.AltHand);
    /// Cycles the selected item in the equipment-1 group (up line of the cross UI).
    public void CycleEquipment1() => Inventory.CycleGroup(InventoryGroup.Equipment1);
    /// Cycles the selected item in the equipment-2 group (down line of the cross UI).
    public void CycleEquipment2() => Inventory.CycleGroup(InventoryGroup.Equipment2);
    /// Triggers the activate event on the selected equipment-1 item (if any).
    public void ActivateEquipment1() => Inventory.ActivateEquipment(InventoryGroup.Equipment1);
    /// Triggers the activate event on the selected equipment-2 item (if any).
    public void ActivateEquipment2() => Inventory.ActivateEquipment(InventoryGroup.Equipment2);
    #endregion

    /// <summary>
    /// Attempts to add an item to the character's inventory. If no preferred group
    /// is given, the first compatible group with space is used; if all compatible
    /// groups are full, the currently selected item in the first compatible group
    /// is swapped out. Returns the item that was switched out, or null.
    /// </summary>
    public Item PickupItem(Item newItem, InventoryGroup? preferredGroup = null) {return Inventory.PickupItem(newItem, preferredGroup);}

    public IInteractable FindInteractables()
    {
        ContactFilter2D interactEventable_filter = new ContactFilter2D();
        interactEventable_filter.SetLayerMask(IInteractable.InteractableMask);
        interactEventable_filter.useLayerMask = true; // Actively use the mask
        interactEventable_filter.useTriggers = true;
        Physics2D.OverlapCircle(Position, interactEvention_range, interactEventable_filter, interactEventables_in_range);
        IInteractable closest_interactEventable = null;
        if (interactEventables_in_range.Count > 0)
        {
            Debug.Log("target acquried");
            closest_interactEventable = interactEventables_in_range[0].GetComponent<IInteractable>();
        }
        return closest_interactEventable;
    }
    #endregion

    #region Movement
    // completely change positions and forget where they wanted to go before
    public void SetPosition(Vector2 new_position)  {Movement.SetPosition(new_position);}
    public void StartMove(Vector2 MoveDir) {
        characterRelay.Invoke(CharacterEvent.MoveStart);
        Movement.StartMove(MoveDir);
    }
    public void StopMove() {
        characterRelay.Invoke(CharacterEvent.MoveEnd);   
        Movement.StopMove();
    }

    // return how long it is expected to take for the operator to reach their position
    public float GetTravelTime() {return Movement.GetTravelTime();}
    public void ForceMove(Vector2 direction, float scalar, bool movement_override = false)
    {
        Movement.ForceMove(direction, scalar, movement_override);
    }
    #endregion

    #region Damage/Health System
    public virtual void ChangeHealth(int change_amt) {
        Health.ChangeHealth(change_amt);
        if (change_amt > 0)
        {
            StaggerAim(Random.insideUnitCircle, 0.1f);
        }
    }
    #endregion

    #region Getting Attacked
    public void ApplyAttack(in TargetData targetData, in AttackStats attack)
    {
        ForceMove((Position - targetData.sourcePos).normalized, attack.knockback_amt);
        ChangeHealth(attack.damage);
        
        // if (effect_time > 0)
        // {
        //     if (slow_amt != 1)
        //     {
        //         //targ_move?.ChangeSpeed(slow_amt, effect_time, false);
        //     }
        //     if (total_dot_damage != 0)
        //     {
        //         float damage_per_tick = (float)total_dot_damage/total_dot_ticks;
        //         float tick_rate = effect_time/total_dot_ticks;
        //         // normalize tick rate if damage per tick is less than 1
        //         if (Mathf.Abs(damage_per_tick) < 1)
        //         {
        //             float rescale = 1/damage_per_tick;
        //             Debug.Log(rescale + ", dpt " + damage_per_tick);
        //             damage_per_tick = 1;
        //             tick_rate *= rescale;
        //         }
        //         //target.GetComponent<IHealth>()?.ChangeHealthTick((int)damage_per_tick, effect_time, tick_rate);
        //     }
        // }
    }    

    #endregion

    #region  AI Stuff
    public void SetFaction(int NewFactionID)
    {
        // will join or create their own factions automatically if one is listed.
        // having the "Factionless" ID will cause a new faction with a different ID, hence why we set the faction id to the new faction
        FactionData faction = FactionManager.Instance.RegisterFaction(NewFactionID);
        Squad factionSquad = faction.AddMember(this);
        FactionID = faction.FactionID;
        gameObject.layer = faction.FactionLayer;
        _behaviorController.SetSquad(factionSquad);
    }
    public float GetRange()
    {
        return 0;
    }

    public TargetData GetTargetData(TargetDataRequest targetDataRequest)
    {
        TargetData newTargData = new TargetData(Position, Vector2.zero, Vector2.zero, Vector2.zero, CharacterFaction.GetTargetMask(targetDataRequest.TargetFaction), this);
        return newTargData;
    }

    #endregion

    #region Stats & Status Changes


    #endregion
    #region UI
    public void SetHighlight(bool isActive)
    {
        SelectionHighlights.SetActive(isActive);
    }

    #endregion
    #region Debug Gizmos
    void OnDrawGizmosSelected()
    {
        // Draw ranges when properly initialized
        if (base_data)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawWireSphere(transform.position, curr_range);
            Gizmos.color = Color.gray;
            Gizmos.DrawWireSphere(transform.position, base_range);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, close_range);
        }
    }
    #endregion
}