using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Singleton controller for the character-centred inventory cross.
/// Lazily instantiates the InventoryCanvas prefab and builds slot visuals
/// from InventorySlotUI prefab instances when inventory contents change.
/// </summary>
public class InventoryCrossUI : MonoBehaviour
{
    private const string CanvasPrefabPath = "Prefabs/UI/Canvas/InventoryCanvas";
    private const string SlotPrefabPath = "Prefabs/UI/InventorySlotUI";

    private static InventoryCrossUI _instance;
    public static InventoryCrossUI Instance
    {
        get
        {
            if (_instance != null)
                return _instance;

            _instance = FindFirstObjectByType<InventoryCrossUI>();
            if (_instance != null)
                return _instance;

            GameObject prefab = Resources.Load<GameObject>(CanvasPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"InventoryCrossUI: missing prefab at Resources/{CanvasPrefabPath}");
                return null;
            }

            GameObject canvasObj = Instantiate(prefab);
            canvasObj.name = "InventoryCanvas";
            DontDestroyOnLoad(canvasObj);

            _instance = canvasObj.GetComponentInChildren<InventoryCrossUI>(true);
            if (_instance == null)
                Debug.LogError("InventoryCrossUI: InventoryCanvas prefab has no InventoryCrossUI component.");
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("References")]
    [SerializeField] private RectTransform crossRoot;
    [SerializeField] private RectTransform mainHandLine;
    [SerializeField] private RectTransform altHandLine;
    [SerializeField] private RectTransform upLine;
    [SerializeField] private RectTransform downLine;
    [SerializeField] private GameObject slotPrefab;

    [Header("Runtime")]
    public Character active_character;
    public float showDuration = 1.5f;

    private class SlotView
    {
        public GameObject Root;
        public Image Icon;
        public GameObject Selected;
        public GameObject Unusable;
    }

    private readonly Dictionary<InventoryGroup, List<SlotView>> _views = new Dictionary<InventoryGroup, List<SlotView>>();

    private Canvas _canvas;
    private InventoryComponent _inventory;
    private bool _heldOpen;
    private float _showTimer;
    private bool _rebuildRequested = true;
    private bool _visible;

    #region Unity Lifecycle
    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(transform.root.gameObject);

        _canvas = GetComponentInParent<Canvas>();
        if (_canvas == null)
            _canvas = GetComponent<Canvas>();

        ResolveReferences();
        EnsureSlotPrefab();
        SetLinesActive(false);
    }

    private void OnEnable()
    {
        _rebuildRequested = true;
    }

    private void OnDisable()
    {
        UnbindInventory();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
        UnbindInventory();
    }

    private void Update()
    {
        EnsureCanvasCamera();

        if (active_character == null)
        {
            SetVisible(false);
            return;
        }

        BindInventory();

        if (_showTimer > 0f)
            _showTimer -= Time.deltaTime;

        bool visible = _heldOpen || _showTimer > 0f;
        SetVisible(visible);
        if (!visible)
            return;

        PositionCrossRoot();

        if (_rebuildRequested)
            Rebuild();

        RefreshVisuals();
    }
    #endregion

    #region Public API
    public static InventoryCrossUI GetOrCreate() => Instance;

    public static void SetActiveCharacter(Character character)
    {
        InventoryCrossUI ui = GetOrCreate();
        if (ui == null)
            return;

        ui.active_character = character;
        ui._rebuildRequested = true;
    }

    public void SetInventoryOpen(bool isOpen)
    {
        _heldOpen = isOpen;
        if (isOpen)
            _showTimer = showDuration;
    }

    public void ShowBriefly()
    {
        _showTimer = showDuration;
    }
    #endregion

    #region Setup
    private void ResolveReferences()
    {
        if (crossRoot == null)
        {
            Transform named = transform.Find("InventoryUI") ?? transform.Find("InventoryCross") ?? transform.Find("Cross");
            crossRoot = named as RectTransform;
            if (crossRoot == null && transform is RectTransform selfRect && GetLineContainer("MainHand") != null)
                crossRoot = selfRect;
        }

        if (crossRoot == null)
        {
            Debug.LogError("InventoryCrossUI: crossRoot is not assigned and could not be found.", this);
            return;
        }

        if (mainHandLine == null) mainHandLine = FindLine("MainHand");
        if (altHandLine == null) altHandLine = FindLine("AltHand");
        if (upLine == null) upLine = FindLine("Up");
        if (downLine == null) downLine = FindLine("Down");
    }

    private RectTransform FindLine(string name)
    {
        if (crossRoot == null)
            return null;

        Transform found = crossRoot.Find(name);
        return found as RectTransform;
    }

    private Transform GetLineContainer(string name)
    {
        Transform found = transform.Find(name);
        if (found == null)
        {
            Transform cross = transform.Find("InventoryUI") ?? transform.Find("InventoryCross");
            if (cross != null)
                found = cross.Find(name);
        }
        return found;
    }

    private void EnsureSlotPrefab()
    {
        if (slotPrefab == null)
            slotPrefab = Resources.Load<GameObject>(SlotPrefabPath);

        if (slotPrefab == null)
            Debug.LogError($"InventoryCrossUI: missing slot prefab at Resources/{SlotPrefabPath}", this);
    }

    private void EnsureCanvasCamera()
    {
        if (_canvas == null)
            return;
        if (_canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return;
        if (_canvas.worldCamera == null)
            _canvas.worldCamera = Camera.main;
    }

    private void BindInventory()
    {
        InventoryComponent inventory = active_character != null ? active_character.Inventory : null;
        if (inventory == _inventory)
            return;

        UnbindInventory();
        _inventory = inventory;

        if (_inventory != null)
        {
            _inventory.OnGroupChanged += HandleGroupChanged;
            _inventory.OnEquipStateChanged += HandleEquipChanged;
        }

        _rebuildRequested = true;
    }

    private void UnbindInventory()
    {
        if (_inventory == null)
            return;

        _inventory.OnGroupChanged -= HandleGroupChanged;
        _inventory.OnEquipStateChanged -= HandleEquipChanged;
        _inventory = null;
    }

    /// <summary>
    /// Inventory event: raised when the selected item of any group changes.
    /// Marks the cross for rebuilding so slot visuals reflect the new selection.
    /// </summary>
    private void HandleGroupChanged(InventoryGroup group)
    {
        _showTimer = showDuration;
        _rebuildRequested = true;
    }

    /// <summary>
    /// Inventory event: raised when equip state changes (two-handed, blocked hands, etc.).
    /// Marks the cross for rebuilding so the Unusable overlay reflects the new state.
    /// </summary>
    private void HandleEquipChanged()
    {
        _rebuildRequested = true;
    }
    #endregion

    #region Layout
    private void PositionCrossRoot()
    {
        if (crossRoot == null)
            return;

        if (_canvas == null)
        {
            crossRoot.position = active_character.Position;
            return;
        }

        Camera worldCamera = _canvas.worldCamera != null ? _canvas.worldCamera : Camera.main;
        RectTransform canvasRect = _canvas.transform as RectTransform;
        if (canvasRect == null)
            return;

        Vector3 screenPoint = worldCamera != null
            ? worldCamera.WorldToScreenPoint(active_character.Position)
            : (Vector3)active_character.Position;

        Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, uiCamera, out Vector2 localPoint))
            crossRoot.anchoredPosition = localPoint;
    }

    private void Rebuild()
    {
        if (_inventory == null)
            return;

        EnsureSlotPrefab();

        for (int i = 0; i < InventoryComponent.GroupCount; i++)
        {
            InventoryGroup group = (InventoryGroup)i;
            if (!_views.TryGetValue(group, out List<SlotView> views))
            {
                views = new List<SlotView>();
                _views[group] = views;
            }

            InventoryGroupState state = _inventory.GetGroup(group);
            int count = state != null ? state.Items.Count : 0;
            RectTransform line = GetLine(group);

            while (views.Count < count)
                views.Add(CreateView(line));

            while (views.Count > count)
            {
                SlotView last = views[views.Count - 1];
                views.RemoveAt(views.Count - 1);
                if (last != null && last.Root != null)
                {
                    last.Root.SetActive(false);
                    Destroy(last.Root);
                }
            }
        }

        _rebuildRequested = false;
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (_inventory == null)
            return;

        for (int i = 0; i < InventoryComponent.GroupCount; i++)
        {
            InventoryGroup group = (InventoryGroup)i;
            InventoryGroupState state = _inventory.GetGroup(group);
            if (!_views.TryGetValue(group, out List<SlotView> views))
                continue;

            for (int j = 0; j < views.Count; j++)
            {
                SlotView view = views[j];
                bool hasItem = state != null && j < state.Items.Count;
                if (view.Root != null)
                    view.Root.SetActive(hasItem);
                if (!hasItem)
                    continue;

                Item item = state.Items[j];
                Sprite sprite = item != null && item.ItemBaseData != null ? item.ItemBaseData.ui_image : null;
                bool selected = j == state.SelectedIndex;
                bool blocked = state.IsBlocked;

                if (view.Icon != null)
                {
                    view.Icon.sprite = sprite;
                    view.Icon.enabled = sprite != null;
                    view.Icon.color = Color.white;
                }

                if (view.Selected != null)
                    view.Selected.SetActive(selected);

                if (view.Unusable != null)
                    view.Unusable.SetActive(blocked);
            }
        }
    }

    private RectTransform GetLine(InventoryGroup group)
    {
        switch (group)
        {
            case InventoryGroup.MainHand: return mainHandLine;
            case InventoryGroup.AltHand: return altHandLine;
            case InventoryGroup.Equipment1: return upLine;
            case InventoryGroup.Equipment2: return downLine;
            default: return null;
        }
    }

    private SlotView CreateView(RectTransform parent)
    {
        SlotView view = new SlotView();
        if (slotPrefab == null || parent == null)
        {
            Debug.LogError("InventoryCrossUI: cannot create slot view without slot prefab and line container.", this);
            view.Root = new GameObject("Slot_Missing");
            view.Root.transform.SetParent(parent, false);
            return view;
        }

        GameObject slot = Instantiate(slotPrefab, parent);
        slot.name = "InventorySlot";
        view.Root = slot;

        Image[] images = slot.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            image.raycastTarget = false;

            string imageName = image.gameObject.name;
            if (imageName == "Image")
                view.Icon = image;
            else if (imageName == "Selected")
                view.Selected = image.gameObject;
            else if (imageName == "Unusable")
                view.Unusable = image.gameObject;
        }

        // Fallback: if names differ, use the first non-root image as icon.
        if (view.Icon == null)
        {
            foreach (Image image in images)
            {
                if (image.gameObject == slot)
                    continue;
                if (view.Selected == image.gameObject || view.Unusable == image.gameObject)
                    continue;
                view.Icon = image;
                break;
            }
        }

        // Prefab defaults: Selected/Unusable may be active in authoring; visuals control them.
        if (view.Selected != null) view.Selected.SetActive(false);
        if (view.Unusable != null) view.Unusable.SetActive(false);

        return view;
    }

    private void SetVisible(bool visible)
    {
        if (_visible == visible)
            return;

        _visible = visible;
        SetLinesActive(visible);
    }

    private void SetLinesActive(bool active)
    {
        if (mainHandLine != null) mainHandLine.gameObject.SetActive(active);
        if (altHandLine != null) altHandLine.gameObject.SetActive(active);
        if (upLine != null) upLine.gameObject.SetActive(active);
        if (downLine != null) downLine.gameObject.SetActive(active);
    }
    #endregion
}
