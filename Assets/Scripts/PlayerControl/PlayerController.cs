using System;
using System.Collections;
using System.Collections.Generic;
using GameAI.Factions;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;


// is generally a manager class used to convert inputs into in-game actions via the player character
// when switched to command mode, this becomes the body of the camera
public class PlayerController : MonoBehaviour
{    
    // Input Map
    private PlayerInput _playerInput;

    // Input Actions - direct input information from input map
    private InputAction _inputMovement;
    private InputAction _inputLookDelta;
    private InputAction _inputUseMain;
    private InputAction _inputUseAlt;
    private InputAction _inputReset;
    private InputAction _inputSprint;
    private InputAction _inputInteract;
    private InputAction _inputScroll;
    private InputAction _inputCommanding;
    private InputAction _inputCycleMain;
    private InputAction _inputCycleAlt;
    private InputAction _inputCycleEquip1;
    private InputAction _inputCycleEquip2;
    private InputAction _inputInventoryHold;
    private InputAction _inputActivateEquip1;
    private InputAction _inputActivateEquip2;

    // Inventory cross state
    private bool _inventoryOpen;
    private ItemUIController _itemUIController;

    // Input Relay!
    public InputEventRelay CharacterInputRelay;
    public InputEventRelay CommandInputRelay;

    // Camera Control
    // [SerializeField] CameraController main_cam_controller;
    [SerializeField] CinemachineCamera main_cinema_cam;
    [SerializeField] Camera main_cam;
    private CameraController _cameraController;

    // Pointer/Mouse Control
    [SerializeField] PointerController _pointerController;
    private Vector2 pointer_world_pos = Vector2.zero; // access where the player's pointer is in the game world
    private Vector2 pointer_viewport_pos = Vector2.zero; // access where the player's pointer is in the UI
    public float sensitivity = 3;
    
    // temporary. testing for player input
    public Character active_character;

    // Faction Mechanic Controller
    private bool _isCommanding = false;
    private FactionData _playerFaction;
    private Squad _playerSquad => active_character.CharacterSquad;
    private Vector2 cmd_view_move_dir; // used to move camera when scoping map

    public float sprintForce = 150;
    public float minSprintSpeed = 0.5f;
    public float sprintSpeedInc = 2;
    public float currSprintSpeed = 0f;

    void Awake()
    {
        #region Awake - Inputs
        if (!_playerInput) {_playerInput = GetComponent<PlayerInput>();}

        // map input actions to the controls
        _inputMovement = _playerInput.actions["Move"];
        _inputLookDelta = _playerInput.actions["Look"];
        _inputUseMain = _playerInput.actions["UseMain"];
        _inputUseAlt = _playerInput.actions["UseAlt"];
        _inputReset = _playerInput.actions["Reset"];
        _inputSprint = _playerInput.actions["Sprint"];
        _inputInteract = _playerInput.actions["Interact"];
        _inputScroll = _playerInput.actions["Scroll"];
        _inputCommanding = _playerInput.actions["ToggleCommandMode"];
        _inputCycleMain = _playerInput.actions["CycleMain"];
        _inputCycleAlt = _playerInput.actions["CycleAlt"];
        _inputCycleEquip1 = _playerInput.actions["CycleEquip1"];
        _inputCycleEquip2 = _playerInput.actions["CycleEquip2"];
        _inputInventoryHold = _playerInput.actions["InventoryHold"];
        _inputActivateEquip1 = _playerInput.actions["ActivateEquip1"];
        _inputActivateEquip2 = _playerInput.actions["ActivateEquip2"];


        // connect public events to input actions
        _inputMovement.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.MoveStart, ctx.ReadValue<Vector2>());};
        _inputMovement.canceled += ctx => {CharacterInputRelay.Invoke(CharacterEvent.MoveEnd);};
        _inputLookDelta.started += ctx => {SetLookPosition(ctx.ReadValue<Vector2>());};


        _inputUseMain.performed += ctx => {
            if (_inventoryOpen) {CharacterInputRelay.Invoke(CharacterEvent.CycleMain); return;}
            CharacterInputRelay.Invoke(CharacterEvent.MainStart);
        };
        _inputUseMain.canceled += ctx => {if (!_inventoryOpen) CharacterInputRelay.Invoke(CharacterEvent.MainEnd);};
        _inputUseAlt.performed += ctx => {
            if (_inventoryOpen) {CharacterInputRelay.Invoke(CharacterEvent.CycleAlt); return;}
            CharacterInputRelay.Invoke(CharacterEvent.AltStart);
        };
        _inputUseAlt.canceled += ctx => {if (!_inventoryOpen) CharacterInputRelay.Invoke(CharacterEvent.AltEnd);};
        

        _inputReset.started += ctx => {CharacterInputRelay.Invoke(UsableEvent.ResetStart);};
        _inputSprint.started += ctx => {SprintStart();};
        _inputSprint.canceled += ctx => {SprintEnd();};
        _inputInteract.started += ctx => {CharacterInputRelay.Invoke(CharacterEvent.Interact);};
        _inputInteract.started += ctx => {CommandInputRelay.Invoke(CharacterEvent.Interact);};

        _inputScroll.performed += ctx => {InputScroll(ctx.ReadValue<Vector2>());};

        // Inventory cross inputs
        _inputCycleMain.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.CycleMain);};
        _inputCycleAlt.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.CycleAlt);};
        _inputCycleEquip1.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.CycleEquip1);};
        _inputCycleEquip2.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.CycleEquip2);};
        _inputActivateEquip1.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.Equipment1Activate);};
        _inputActivateEquip2.performed += ctx => {CharacterInputRelay.Invoke(CharacterEvent.Equipment2Activate);};
        _inputInventoryHold.performed += ctx => {SetInventoryOpen(true);};
        _inputInventoryHold.canceled += ctx => {SetInventoryOpen(false);};

        // Command-related inputs
        _inputUseMain.performed += ctx => {if (!_inventoryOpen) CommandInputRelay.Invoke(CharacterEvent.MainStart);};
        _inputCommanding.performed += ctx => {SetCommandMode(!_isCommanding);};

        // Setup Input Relays
        CharacterInputRelay = new InputEventRelay(
            new (Enum, Type)[] {
                (GlobalEvent.Update, typeof(Action)),
                
                //(InterfaceEvent.Scroll, typeof(Action<Vector2>)),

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
            }
        );
        CommandInputRelay = new InputEventRelay(
            new (Enum, Type)[] {
                (InterfaceEvent.Scroll, typeof(Action<Vector2>)),

                (CharacterEvent.MoveStart, typeof(Action<Vector2>)),
                (CharacterEvent.MoveEnd, typeof(Action)),
                (CharacterEvent.MainStart, typeof(Action)), 
                (CharacterEvent.AltStart, typeof(Action)), 
                (CharacterEvent.LookPos, typeof(Action<Vector2>)), 
                (CharacterEvent.Interact, typeof(Action))
            }
        );


        _inputMovement.performed += ctx => {cmd_view_move_dir = ctx.ReadValue<Vector2>();};
        _inputMovement.canceled += ctx => {cmd_view_move_dir = Vector2.zero;};

        CommandInputRelay.ConnectEvent(CharacterEvent.MainStart,  (Action)(() => {FactionInspector.SetAnchor(pointer_world_pos);}));
        CommandInputRelay.ConnectEvent(CharacterEvent.Interact,  (Action)(() => {FactionInspector.SetSquadSelection();}));

        #endregion

        #region Awake - Pointer
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _pointerController = new PointerController(main_cam);
        //_cameraController = new CameraController();
        #endregion
    }

    void Start()
    {
        SetPlayerCharacter(active_character);

        // setup faction control
        _playerFaction = FactionManager.Instance.RegisterFaction(FactionManager.PlayerFactionID);
        FactionInspector.SetFaction(_playerFaction);
        FactionInspector.SetSquadSelection(0);
        // setup UI components
        SetCommandMode(false);  



        // setup control UI
    }

    public void SprintStart()
    {
        active_character.Movement.ChangeSpeed(sprintSpeedInc);
        active_character.ForceMove(active_character.Movement.MoveDir, sprintForce, true);
        //active_character.Movement.SlideTime += 1;
        currSprintSpeed = sprintSpeedInc;
        
    }
    public void SprintEnd()
    {
        //active_character.Movement.SlideTime -= 1;
        active_character.Movement.ChangeSpeed(-currSprintSpeed);
        currSprintSpeed = 0;
    }


    // update the accel values on input

    // get player control
    void SetPlayerCharacter(Character set_character)
    {
        //active_character?.ConnectPlayer(this);
        set_character?.LinkController(CharacterInputRelay);
        set_character.SetFaction(FactionManager.PlayerFactionID);
        set_character.isAIActive = false;
        // set camera target
        main_cinema_cam.Target.TrackingTarget = set_character.transform;
        if (CanvasController.Instance)
        {
            _itemUIController = CanvasController.Instance.PlayerHUD.GetComponent<ItemUIController>();
            if (_itemUIController)
            {
                _itemUIController.active_character = set_character;
                _itemUIController.SetActiveCharacter(set_character);
            }
        }
        
    }

    void Update()
    {        
        if (active_character)
        {
            pointer_world_pos = _pointerController.GetSourceTo_worldPos(active_character.Position);
            CharacterInputRelay.Invoke(CharacterEvent.LookPos, pointer_world_pos);   
        }
            

        if (_isCommanding && cmd_view_move_dir != Vector2.zero)
        {
            transform.position += (Vector3)cmd_view_move_dir * Time.deltaTime * 10f;
        }

        CharacterInputRelay.Invoke(GlobalEvent.Update);   
    }
    void FixedUpdate()
    {
        if (currSprintSpeed > 0)
        {
            float prevSprintSpeed = currSprintSpeed;
            currSprintSpeed = Mathf.Max(minSprintSpeed, currSprintSpeed -= Time.deltaTime);
            active_character.Movement.ChangeSpeed(-prevSprintSpeed);
            active_character.Movement.ChangeSpeed(currSprintSpeed);
        }
    }
    private void SetLookPosition(Vector2 lookDelta)
    {
        if (active_character)
            _pointerController.UpdateDelta(lookDelta * sensitivity, active_character.Position);

        FactionInspector.SetCursorPosition(pointer_world_pos);
    }

    #region UI Interaction
    public void InputScroll(Vector2 scrollVec)
    {
        if (!_inventoryOpen)
            return;

        if (scrollVec.y > 0.1f)
            CharacterInputRelay.Invoke(CharacterEvent.CycleEquip1);
        else if (scrollVec.y < -0.1f)
            CharacterInputRelay.Invoke(CharacterEvent.CycleEquip2);
    }

    public void SetInventoryOpen(bool isOpen)
    {
        _inventoryOpen = isOpen;
        if (_itemUIController)
            _itemUIController.SetInventoryOpen(isOpen);

        // Stop any held attacks while the cross is open.
        if (isOpen)
        {
            CharacterInputRelay.Invoke(CharacterEvent.MainEnd);
            CharacterInputRelay.Invoke(CharacterEvent.AltEnd);
        }
    }



    void SetCommandMode(bool mode)
    {
        _isCommanding = mode;


        this.transform.position = active_character.Position;
        main_cinema_cam.Target.TrackingTarget = _isCommanding ? transform : active_character.transform;
        CharacterInputRelay.Invoke(CharacterEvent.MoveEnd);
        
        // stop anything the player mightve been doing
        if (_isCommanding)
        {
            SetInventoryOpen(false);
            CharacterInputRelay.Invoke(CharacterEvent.MainEnd);
            CharacterInputRelay.Invoke(CharacterEvent.AltEnd);
        }
        CharacterInputRelay.IsActive = !_isCommanding;
        
        // enable 
        CommandInputRelay.IsActive = _isCommanding;
        FactionInspector.SetActive(_isCommanding);

        
    }
    #endregion
}
