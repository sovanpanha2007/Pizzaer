using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// The "boss" of the game. Only one in the scene (on Core_GameManager).
// The loop is level-agnostic: orders, shop name, objective text and the next
// scene are configured per level in the Inspector / LevelDefinition.
public class DeliveryManager : MonoBehaviour
{
    public static DeliveryManager Instance;

    [Header("Orders (one per customer)")]
    public List<DeliveryOrder> orders = new List<DeliveryOrder>();

    [Header("Level Identity")]
    public string levelLabel = "TOWN";
    [Tooltip("Name used in mission and dialogue text.")]
    public string shopDisplayName = "Grandpa Lim's Pizza Shop";
    [Tooltip("Loaded by the win screen's Next Shift button. Empty = final level.")]
    public string nextSceneName = "";

    [Header("Mission Text (use {shop}, {pizza}, {customer}, {house})")]
    public string pickupObjective = "Pick up pizza at {shop}";
    public string deliverObjective = "Deliver {pizza} pizza to {customer}";
    public string nextPickupObjective = "Pick up the next pizza at {shop}";
    public string completeObjective = "Shift complete! All pizzas delivered.";

    [Header("Dialogue")]
    public string chefName = "Chef Lim";

    [Header("HUD / Timer")]
    [Tooltip("Seconds added to the shift timer after every successful delivery.")]
    public int timeBonusPerDelivery = 15;
    [Tooltip("Optional penalty for a wrong-house delivery. 0 = no penalty yet.")]
    public int wrongHouseTimePenalty = 0;

    [Header("Events (future lose conditions, NPC receivers, upgrades)")]
    public UnityEvent onPizzaPickedUp;
    public UnityEvent onDeliveryCompleted;
    public UnityEvent onWrongHouse;
    public UnityEvent onLevelCompleted;
    public UnityEvent onLevelFailed;

    [Header("Runtime (read only)")]
    public int money = 0;
    public int currentIndex = 0;
    public bool hasPizza = false;
    public bool levelFinished = false;

    UIManager ui;
    HUDManager hud;
    ShiftTimer shiftTimer;
    TargetMarker marker;
    InteractZone shop;
    Dictionary<int, InteractZone> houses = new Dictionary<int, InteractZone>();
    bool ready;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ui = FindFirstObjectByType<UIManager>();
        hud = HUDManager.Instance != null ? HUDManager.Instance : FindFirstObjectByType<HUDManager>();
        shiftTimer = ShiftTimer.Instance != null ? ShiftTimer.Instance : FindFirstObjectByType<ShiftTimer>();
        marker = FindFirstObjectByType<TargetMarker>();

        // Find the shop and all houses in the scene.
        foreach (InteractZone zone in FindObjectsByType<InteractZone>(FindObjectsSortMode.None))
        {
            if (zone.zoneType == ZoneType.Shop)
            {
                if (shop != null) Debug.LogWarning("[Delivery] More than one shop zone in the scene. Using " + zone.name + ".");
                shop = zone;
            }
            else
            {
                if (houses.ContainsKey(zone.houseNumber)) Debug.LogWarning("[Delivery] Two houses share number " + zone.houseNumber + ".");
                houses[zone.houseNumber] = zone;
            }
        }

        if (shop == null || marker == null)
        {
            Debug.LogError("[Delivery] Missing shop zone or Target_marker in the scene!");
            return;
        }

        if (orders.Count == 0)
        {
            Debug.LogError("[Delivery] The orders list is empty. Add orders on Core_GameManager!");
            return;
        }

        ready = true;
        currentIndex = 0;
        hasPizza = false;
        levelFinished = false;
        money = LevelProgress.Money;
        LevelProgress.BeginLevel(money);

        if (shiftTimer != null)
        {
            shiftTimer.onShiftEnded.RemoveListener(OnShiftEnded);
            shiftTimer.onShiftEnded.AddListener(OnShiftEnded);
        }

        SetOrderText(Fmt(pickupObjective));
        marker.MoveTo(shop.transform);

        if (hud != null)
        {
            hud.SetHUDVisible(true);
            hud.UpdateMoney(money);
            hud.UpdateMission(Fmt(pickupObjective), 0, orders.Count);
            hud.UpdateCarryStatus(false);
        }
    }

    void OnDestroy()
    {
        if (shiftTimer != null && shiftTimer.onShiftEnded != null)
            shiftTimer.onShiftEnded.RemoveListener(OnShiftEnded);
    }

    // Picks the right prompt for the zone the player is standing in.
    void ShowPromptForZone(InteractZone zone)
    {
        if (!ready || levelFinished) return;

        if (hud == null)
        {
            if (ui != null) ui.ShowPrompt(true);
            return;
        }

        if (currentIndex >= orders.Count)
        {
            hud.HideInteractionPrompt();
            return;
        }

        if (zone.zoneType == ZoneType.Shop)
        {
            if (!hasPizza) hud.ShowInteractionPrompt("E", "Pick Up Pizza");
            else hud.HideInteractionPrompt();
        }
        else
        {
            // The red pin sits above the customer's house. Only offer the
            // drop-off at the house that is actually expecting the pizza.
            DeliveryOrder order = currentIndex < orders.Count ? orders[currentIndex] : null;
            bool isCustomerHouse = order != null && zone.houseNumber == order.houseNumber;

            if (hasPizza && isCustomerHouse) hud.ShowInteractionPrompt("E", "Deliver Pizza");
            else hud.HideInteractionPrompt();
        }
    }

    // Called by InteractZone when the player walks in.
    public void PlayerEntered(InteractZone zone)
    {
        if (!ready) return;
        ShowPromptForZone(zone);
    }

    // Called by InteractZone when the player walks out.
    public void PlayerLeft(InteractZone zone)
    {
        if (!ready) return;

        if (hud != null) hud.HideInteractionPrompt();
        else if (ui != null) ui.ShowPrompt(false);
    }

    // Called by InteractZone when the player presses E inside a zone.
    public void Interact(InteractZone zone)
    {
        if (!ready || levelFinished) return;
        if (currentIndex >= orders.Count) return; // game already finished

        DeliveryOrder order = orders[currentIndex];

        if (zone.zoneType == ZoneType.Shop)
        {
            if (hasPizza)
            {
                ShowDialogue(chefName, "You already have a pizza. Go deliver it!");
                PlaySound(Sfx.Wrong);
                if (hud != null) hud.HideInteractionPrompt();
                return;
            }

            hasPizza = true;
            PlaySound(Sfx.Pickup);
            ShowDialogue(chefName, "Go to " + order.DisplayName + " to deliver a " + order.pizzaName + " pizza!");
            SetOrderText(Fmt(deliverObjective, order));

            if (hud != null)
            {
                hud.UpdateCarryStatus(true);
                hud.UpdateMission(Fmt(deliverObjective, order), currentIndex, orders.Count);
            }

            if (houses.ContainsKey(order.houseNumber))
                marker.MoveTo(houses[order.houseNumber].transform);
            else
                Debug.LogError("[Delivery] House #" + order.houseNumber + " is not in the scene!");

            if (onPizzaPickedUp != null) onPizzaPickedUp.Invoke();
        }
        else // House
        {
            if (!hasPizza || zone.houseNumber != order.houseNumber)
            {
                string line = !hasPizza
                    ? "You don't have a pizza to deliver."
                    : order.DisplayName + " didn't order pizza.";
                ShowDialogue(order.DisplayName, line);
                PlaySound(Sfx.Wrong);

                if (onWrongHouse != null) onWrongHouse.Invoke();
                if (wrongHouseTimePenalty > 0) AddTimePenalty(wrongHouseTimePenalty);
                return;
            }

            hasPizza = false;
            money += order.reward;
            LevelProgress.CommitMoney(money);
            SetMoneyText(money);
            ShowDialogue(order.customerName, order.customerLine);
            currentIndex++;
            if (hud != null)
            {
                hud.UpdateCarryStatus(false);
                hud.UpdateMoney(money);
            }

            if (onDeliveryCompleted != null) onDeliveryCompleted.Invoke();

            if (currentIndex >= orders.Count)
            {
                FinishLevel();
            }
            else
            {
                PlaySound(Sfx.Deliver);
                SetOrderText(Fmt(nextPickupObjective));
                marker.MoveTo(shop.transform);

                if (hud != null)
                    hud.UpdateMission(Fmt(nextPickupObjective), currentIndex, orders.Count);

                // Successful deliveries extend the shift and play the HUD popup.
                if (shiftTimer != null) shiftTimer.AddTime(timeBonusPerDelivery);
                else if (hud != null) hud.ShowTimeBonus(timeBonusPerDelivery);
            }
        }

        // The state changed (picked up / delivered), so refresh the prompt.
        ShowPromptForZone(zone);
    }

    void FinishLevel()
    {
        levelFinished = true;
        PlaySound(Sfx.Win); // the win sound replaces the deliver sound
        if (marker != null) marker.Hide();
        if (hud != null)
        {
            hud.HideInteractionPrompt();
            hud.UpdateMission(Fmt(completeObjective), orders.Count, orders.Count);
        }

        LevelProgress.CommitMoney(money);
        LevelProgress.CompleteLevel();

        if (onLevelCompleted != null) onLevelCompleted.Invoke();
        if (ui != null) ui.ShowWin(money);
        else Debug.Log("[Delivery] Level complete. Money: $" + money);
    }

    // ShiftTimer calls this through onShiftEnded.
    void OnShiftEnded()
    {
        if (!ready || levelFinished) return;
        if (currentIndex >= orders.Count) return;

        levelFinished = true;
        LevelProgress.FailLevel();

        if (hud != null) hud.HideInteractionPrompt();
        if (onLevelFailed != null) onLevelFailed.Invoke();

        string reason = "Time's up! You delivered " + currentIndex + " / " + orders.Count + " pizzas.";
        if (ui != null) ui.ShowFail(reason);
        else Debug.LogWarning("[Delivery] " + reason);
    }

    // Public hook for future infractions (jaywalking, restricted areas, etc.).
    public void AddTimePenalty(int seconds)
    {
        if (seconds <= 0 || levelFinished) return;

        if (shiftTimer != null) shiftTimer.AddPenalty(seconds);
        else if (hud != null) hud.ShowTimePenalty(seconds);
    }

    public void AddTimeBonus(int seconds)
    {
        if (seconds <= 0 || levelFinished) return;

        if (shiftTimer != null) shiftTimer.AddTime(seconds);
        else if (hud != null) hud.ShowTimeBonus(seconds);
    }

    string Fmt(string template, DeliveryOrder order = null)
    {
        if (string.IsNullOrEmpty(template)) return "";
        string s = template.Replace("{shop}", shopDisplayName);
        if (order != null)
        {
            s = s.Replace("{pizza}", order.pizzaName)
                 .Replace("{customer}", order.DisplayName)
                 .Replace("{house}", order.houseNumber.ToString());
        }
        return s;
    }

    void SetOrderText(string text)
    {
        if (ui != null) ui.SetOrder(text);
    }

    void SetMoneyText(int amount)
    {
        if (ui != null) ui.SetMoney(amount);
        else if (hud != null) hud.UpdateMoney(amount);
    }

    void ShowDialogue(string speaker, string line)
    {
        if (ui != null) ui.ShowDialogue(speaker, line);
        else Debug.Log("[Dialogue] " + speaker + ": " + line);
    }

    enum Sfx { Pickup, Deliver, Wrong, Win }

    // Plays one sound effect. Works without errors when Core_Audio is not in the scene.
    void PlaySound(Sfx sound)
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            Debug.Log("[Audio] " + sound + " (no Core_Audio in the scene, no sound)");
            return;
        }

        if (audioManager.sfxSource == null)
        {
            Debug.LogWarning("[Audio] " + sound + ": the SFX Source on Core_Audio is not set.");
            return;
        }

        AudioClip clip = null;
        switch (sound)
        {
            case Sfx.Pickup: clip = audioManager.pickupClip; break;
            case Sfx.Deliver: clip = audioManager.deliverClip; break;
            case Sfx.Wrong: clip = audioManager.wrongClip; break;
            case Sfx.Win: clip = audioManager.winClip; break;
        }

        Debug.Log("[Audio] " + sound + (clip == null ? " (no clip set, no sound)" : ""));
        audioManager.Play(clip);
    }
}
