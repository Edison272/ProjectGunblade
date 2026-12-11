using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Splines;


public enum ItemType {Weapon, Support}

/*
The item class is the monobehaviour which manages core functionality- aiming, animations, and mechanics that all weapons & items have
*/
public class Item : MonoBehaviour
{   
    [field: SerializeField] public ItemSO ItemBaseData {get; private set;} // SO contains important base data
    public Character user;
    public Func<TargetDataRequest, TargetData> GetTargetData;

    [field: Header("Inventory")]
    [field: SerializeField] public InventoryGroup Group {get; private set;} = InventoryGroup.MainHand;

    [SerializeReference] private ItemOutput[] _itemOutputs = new ItemOutput[] {}; // determines the attacks available in this item
    [field: SerializeReference] public StackCounter[] stackCounters {get; private set;}



    [field: Header("Aiming")]
    public float _rotScale = 1f; // 0 for no rotation, 1 for instantaneous rotation
    Quaternion curr_rot; // save the current quaternion rotation
    private Vector2 _trueAimDir; // gets the aim direction from the user to the target
    public Vector2 aim_pos {get; private set;} // where the item is supposed to be aimed towards;
    public Vector2 targetPos; // where the item is actually aimed towards (based on _rotScale)
    bool freeze_aiming = false;     // stop this thing from aiming and updating target position
    public delegate void AimDelegate();
    public AimDelegate AimVFX;
    static readonly Quaternion ROTATION_OFFSET = Quaternion.Euler(0, 0, 90f); // RotateTowards() is stupid so we need to offset it

    [field: Header("VFX Body")]
    public Transform rotatorObject; // rotate the object when aiming
    public Transform itemTip; // the "front" of an item which attack type vfx will align to
    public Animator animator => GetComponent<Animator>();
    // VFX STUFF
    private float item_y_offset = 0f; // the y distance from item tip and item's main body position
    private float user_y_offset = 0f; // the y distance from the item's main body position to the user's position
    private float _equipTime;

    // attacking
    private Queue<(float, int, AnimationRequest)> _useRequestQueue = new Queue<(float, int, AnimationRequest)>(); // attacks are off loaded to a queue. (Timestamp, attack index, animation request)

    private InputEventRelay _externalInputRelay; // reference to another input relay which controls the item
    public InputEventRelay ItemInputRelay {get; private set;} // a locally defined input relay


    [Header("SFX")]
    public AudioClip[] fireSFX = new AudioClip[0];

    [field: Header("Modifiers")]
    public float use_spd_scale = 1f;
    public float equip_spd_scale = 1f;
    public float resetSpdScale = 1f;

    // animation speed stats
    public float EquipTime => ItemBaseData.EquipTime * equip_spd_scale;
    public float UnequipTime => ItemBaseData.UnequipTime * equip_spd_scale;
    public float ResetTime => ItemBaseData.ResetTime * resetSpdScale;

    // internal state data
    public bool IsInputsActive {get; private set;} = false; // toggled off/on when equipped/unequipped, and the item toggles select events
    
    // used by external scripts to check whether or not this item needs to be reset. this value is updated when the item is equippend, used, and reset. 
    // Readiness score is generally a time value- equip time, charge time, attack speed, whatever. The lower the time, the higher the score
    public float ReadinessScore {get; private set;} = 0; 
    private float _bestReadinessScore = 0; 

    private bool _noNeedReset = true;
    public bool NeedsReset
    {
        get
            {return !_noNeedReset;}
        set
        {
            _noNeedReset = _noNeedReset && !value;
        }
    }

    private SortingGroup vfx_sorting => GetComponent<SortingGroup>(); // TURN OFF SORTING when picked up by a player or other parent object with sorting. only turn on sorting when in item form

    #region Intializer
    void Awake()
    {
        if (vfx_sorting)
            vfx_sorting.enabled = true;

        if (!itemTip)
            itemTip = this.transform;
        item_y_offset = itemTip.transform.position.y - transform.position.y;
        if (!rotatorObject)
            Debug.LogWarning($"Item: {this.name} is missing a rotatorObject");
    }

    public void Start()
    {
        // if (ItemBaseData) Setup(ItemBaseData);
    }
    #endregion
    public void Update()
    {
        // for use requests
        if (_useRequestQueue.Count > 0 && _useRequestQueue.Peek().Item1 <= Time.time)
        {
            (float, int, AnimationRequest) use_req = _useRequestQueue.Dequeue();
            if (use_req.Item2 != -1)
                UseAttack(use_req.Item2);
            if (use_req.Item3 != null)
                UseAnimation(use_req.Item3);
        }

        // when equipped from inventory, wait on a cooldown before making the item usable
        if (_equipTime > 0)
        {
            _equipTime -= Time.deltaTime;
            if (_equipTime <= 0)
            {
                _equipTime = 0;
                SetItemInputRelay(true);
            }
        }
    }
    #region Aiming
    public void Aim(Vector2 aim_pos)
    {
        this.aim_pos = new Vector2(aim_pos.x, aim_pos.y + user_y_offset);
        AimVFX();
        Vector2 aim_dir = aim_pos - (Vector2)transform.position;
        _trueAimDir = aim_pos - user.Position;
        animator.SetFloat("AimX", _trueAimDir.x);
        animator.SetFloat("AimY", _trueAimDir.y);
        // the ACTUAL aiming aspect (get target position from aim_dir)
        Quaternion aim_rot = Quaternion.LookRotation(Vector3.forward, aim_dir) * ROTATION_OFFSET;
        curr_rot = Quaternion.Lerp(curr_rot, aim_rot, _rotScale);
        targetPos = transform.position + (curr_rot * Vector2.right * aim_dir.magnitude);
    }
    void StaticAim()
    {
        if (!rotatorObject)
            return;
        if(Mathf.Sign(rotatorObject.transform.localScale.x) != Mathf.Sign(_trueAimDir.x)) {
            Vector3 new_vec = rotatorObject.transform.localScale;
            new_vec.x *= -1;
            rotatorObject.transform.localScale = new_vec;
        }
    }
    void DynamicAim()
    {
        if (!rotatorObject)
            return;
        // set the item's rotation towards the target direction
        rotatorObject.transform.rotation = curr_rot;
        // make sure item scale is correct
        if(Mathf.Sign(rotatorObject.transform.localScale.y) != Mathf.Sign(_trueAimDir.x)) {
            Vector3 new_vec = rotatorObject.transform.localScale;
            new_vec.y *= -1;
            rotatorObject.transform.localScale = new_vec;
        }

    }

    #endregion
    #region Item Setup
    // Setup immutable item data when this object is first made
    public void Setup(ItemSO baseData)
    {            
        // already setup; do not continue
        if (!baseData || ItemInputRelay != null)
            return;
        
        ItemBaseData = baseData;
        // setup input relay stuff here
        ItemInputRelay = new InputEventRelay(
            new (Enum, Type)[] {
                (GlobalEvent.Update, typeof(Action)),
                (UsableEvent.Used, typeof(Action)),
                (UsableEvent.Activate, typeof(Action)),
                (UsableEvent.ResetStart, typeof(Action)), 
                (UsableEvent.ResetEnd, typeof(Action)), 
                (UsableEvent.EffectTriggered, typeof(Action)),
                (CharacterEvent.LookPos , typeof(Action<Vector2>)), 
            }
        );

        // deep copy of stack counters because these count for individual ites
        stackCounters = new StackCounter[baseData.StackCounters.Length];
        for (int i = 0; i < baseData.StackCounters.Length; i++)
        {
            stackCounters[i] = baseData.StackCounters[i].GetCopy();
        }
        // deep copy of item effects afterward (important)
        _itemOutputs = new ItemOutput[baseData.ItemOutputs.Length];
        for (int i = 0; i < baseData.ItemOutputs.Length; i++)
        {
            _itemOutputs[i] = baseData.ItemOutputs[i].GetCopy(this);
            
            float currVal = _itemOutputs[i].GetReadinessValue();
            if (currVal > _bestReadinessScore)
            {
                _bestReadinessScore = currVal;
            }

        }

        // set aiming type
        AimVFX = baseData.dynamic_aim ? DynamicAim : StaticAim;
        _rotScale = baseData.rotation_scale;

        // find which stack counters use what inputs, update relay
        foreach(ItemOutput output in _itemOutputs)
        {
            ItemInputRelay.AddEvent(output.OutputEvent.GetInputEvent(), typeof(Action));
            output.SetInputRelay(ItemInputRelay);
        }

        // Equipment items have no hand inputs, so the dedicated activate key drives
        // their primary output directly.
        if (_itemOutputs.Length > 0 && _itemOutputs[0] != null)
            ItemInputRelay.ConnectEvent(UsableEvent.Activate, (Action)_itemOutputs[0].InputEffect);
        List<Enum> active_inputs = new List<Enum>();
        foreach(StackCounter counter in stackCounters)
        {
            counter.GetEvents(active_inputs);
            foreach(Enum input_enum in active_inputs)
            {
                ItemInputRelay.AddEvent(input_enum, typeof(Action));
            }
            active_inputs.Clear();
            counter.SetInputRelay(ItemInputRelay);
        }

        ItemInputRelay.ConnectEvent(UsableEvent.ResetStart, ResetItem);
        ItemInputRelay.ConnectEvent(CharacterEvent.LookPos, (Action<Vector2>)Aim);
        ItemInputRelay.IsActive = false;
    }
    #endregion

    #region Equip/Unequip Control
    // method called externally to start the process of unequipping the item
    public void SetEquipped(bool is_equipped)
    {
        if (animator.GetBool("IsEquipped") == is_equipped)
            return;
        animator.speed = 1/EquipTime;
        if (!is_equipped)
        {
            animator.speed = 1/UnequipTime;
            animator.ResetTrigger("Resetting");
            animator.ResetTrigger("Use");
            SetItemInputRelay(false);
        }
        else
        {
            _equipTime = ItemBaseData.EquipTime;
        }
        ReadinessScore = _bestReadinessScore;;
        animator.SetBool("IsEquipped", is_equipped); // call set equipped function through editor
    }
    /// <summary>
    /// Activates or deactivates all input events on this item's local relay.
    /// Called by SetEquipped when the item is equipped or unequipped, by NewUser
    /// when a character takes ownership, and by ResetItem / AnimResetItem around
    /// reset animations.
    ///
    /// When active, every hand input event the item subscribes to (MainStart /
    /// MainUpdate / MainEnd or AltStart / AltUpdate / AltEnd) is enabled. There
    /// is no main/alt mask anymore — an item responds purely to whatever input
    /// events its outputs and stack counters are wired to.
    /// </summary>
    private void SetItemInputRelay(bool isActive)
    {
        IsInputsActive = isActive;
        ItemInputRelay?.SetEventActive(UsableEvent.ResetStart, isActive);
        ItemInputRelay?.SetEventActive(UsableEvent.ResetEnd, isActive);
        ItemInputRelay?.SetEventActive(UsableEvent.Activate, isActive);
        ApplyHandInputs(isActive);
    }

    /// <summary>
    /// Turns all six hand input events on or off according to <paramref name="isActive"/>.
    /// Individual events only fire if the item's outputs or stack counters actually
    /// subscribe to them (see Setup and SetInventoryGroup). No filtering is done by
    /// inventory group here — any item can be triggered by Main* or Alt* input as
    /// long as it has a matching subscription.
    /// </summary>
    private void ApplyHandInputs(bool isActive)
    {
        ItemInputRelay?.SetEventActive(CharacterEvent.MainStart, isActive);
        ItemInputRelay?.SetEventActive(CharacterEvent.MainUpdate, isActive);
        ItemInputRelay?.SetEventActive(CharacterEvent.MainEnd, isActive);
        ItemInputRelay?.SetEventActive(CharacterEvent.AltStart, isActive);
        ItemInputRelay?.SetEventActive(CharacterEvent.AltUpdate, isActive);
        ItemInputRelay?.SetEventActive(CharacterEvent.AltEnd, isActive);
    }

    /// <summary>Fire the item's Activate event (used by equipment abilities).</summary>
    public void Activate()
    {
        if (ItemInputRelay == null || !IsInputsActive)
            return;

        ItemInputRelay.Invoke(UsableEvent.Activate);
    }
    // Methods called by animator to actually equip the item and make it usuable

    #endregion

    #region Set/Unset Item User
    /// <summary>
    /// Assigns this item to an inventory group (MainHand, AltHand, Equipment1, Equipment2).
    /// The group determines which hand the item is parented to and is used by the inventory
    /// to decide equip/unequip state. Call this before NewUser() so the item's input relay
    /// is set up with the correct hand context.
    /// </summary>
    public void SetInventoryGroup(InventoryGroup group)
    {
        Group = group;
    }

    /// <summary>
    /// Adjusts the item whenever it gets a new user (character). Links the item's local
    /// input relay to the character's input relay so the character's LMB/RMB events reach
    /// the item, then activates the relay and deactivates hand inputs until the item is equipped.
    /// </summary>
    /// <param name="NewInputRelay">The character's input relay to link against.</param>
    /// <param name="new_char_user">The character taking ownership of this item.</param>
    public void NewUser(InputEventRelay NewInputRelay, Character new_char_user)
    {
        NewUser(NewInputRelay, new_char_user.GetTargetData);
        user_y_offset = transform.position.y - new_char_user.Position.y;
        user = new_char_user;
    }
    public void NewUser(InputEventRelay NewInputRelay, Func<TargetDataRequest, TargetData> GetTargetFunc)
    {
        if (vfx_sorting)
            vfx_sorting.enabled = false;
        GetTargetData = GetTargetFunc;
    
        SetInputRelay(NewInputRelay);
        ItemInputRelay.IsActive = true;
        SetItemInputRelay(false);
    }
    private void SetInputRelay(InputEventRelay NewInputRelay)
    {
        // unsubscribe from the previous user's relay if one exists
        if (_externalInputRelay != null) {
            ItemInputRelay.UnlinkRelay(_externalInputRelay);
        }
        // link to the new user's relay so character input reaches this item
        _externalInputRelay = NewInputRelay;
        if (_externalInputRelay != null)
            ItemInputRelay.LinkRelay(_externalInputRelay);
    }
    #endregion
    #region USE THE ITEM
    // adds Use Call to the queue.
    public void UseItemRequest(int attackIndex, AnimationRequest animRequest)
    {
        AttackTypeData atk_data =  ItemBaseData.AttackObjectController.GetAttack(attackIndex).TypeData;

        float atk_obj_time_offset = Time.time + atk_data.AttackDelay;
        if (atk_data.AttackDelay > 0)
        {
            _useRequestQueue.Enqueue((Time.time, -1, animRequest));
            _useRequestQueue.Enqueue((atk_obj_time_offset, attackIndex, null));
        }
        else
        {
            _useRequestQueue.Enqueue((atk_obj_time_offset, attackIndex, animRequest));
        }

        ItemInputRelay.Invoke(UsableEvent.Used);

        for (int i = 0; i < atk_data.ExtraBurst; i++) {
            atk_obj_time_offset += atk_data.BurstDuration/atk_data.ExtraBurst;
            _useRequestQueue.Enqueue((atk_obj_time_offset, attackIndex, animRequest));
        }

        ReadinessScore = 0;
    }
    private void UseAttack(int attackIndex)
    {
        AttackObject atk_obj =  ItemBaseData.AttackObjectController.GetAttack(attackIndex);
        if (atk_obj == null)
        {
            return;
        }

        // request targetting data from attack type
        TargetDataRequest targetDataReq = atk_obj.GetTargetDataReq();
        targetDataReq.TargetPos = targetPos;
        
        // fill in the empty values
        TargetData targ_req = GetTargetData(targetDataReq);
        TargetData get_atk_targ = targ_req.CopyToNewPositions(
            targ_req.sourcePos,
            targetPos,
            itemTip.transform.position,
            new Vector2(0, item_y_offset + user_y_offset)
        );
        ItemBaseData.AttackObjectController.StartAttack(attackIndex, get_atk_targ);
        SFXManager.PlaySFXClip(fireSFX, transform.position, 1f);
        ItemInputRelay.Invoke(UsableEvent.EffectTriggered);
    }
    private void UseAnimation(AnimationRequest animRequest)
    {
        if (animRequest == null)
            return;
        animRequest.Animate(animator);
    }
    #endregion

    #region Reset Item / Data

    // Calls item animator to reset the item
    public void ResetItem() // "reload" the item
    {
        SetItemInputRelay(false);
        ItemInputRelay.Invoke(UsableEvent.ResetStart);
        _noNeedReset = true;
        animator.speed = 1/ResetTime;
        animator.ResetTrigger("Use");
        animator.SetTrigger("Resetting");
        _useRequestQueue.Clear();
    }
    /// <summary>
    /// Called by the animator after the reset animator finishes
    /// </summary>
    public void AnimResetItem() 
    {
        ItemInputRelay.Invoke(UsableEvent.ResetEnd);
        SetItemInputRelay(true);
        ReadinessScore = _bestReadinessScore;
        // use_spd_scale = 1;
        // reset_spd_scale = 1;
        // equip_spd_scale = 1;

        // // reset animator state
        // animator.Rebind();
        // animator.Update(0f);

        // is_equipped = false;
        // reset_timer = 0;

        // input_controller.Reset();
        // functionality_controller.ResetData();
    }
    #endregion

    #region Getting Data
    public float GetAttackRange(int index_override = -1)
    {
        int search_index = 0;
        if (index_override != -1)
            search_index = index_override;

        AttackObject atk_obj =  ItemBaseData.AttackObjectController.GetAttack(search_index);
        return atk_obj.TypeData.Range;
    }

    #endregion
}
