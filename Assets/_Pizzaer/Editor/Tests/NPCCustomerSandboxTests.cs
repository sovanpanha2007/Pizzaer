#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

// Plays the whole two-order delivery loop in Sandbox_Viseth without a person: a fake keyboard presses E,
// the player is moved from zone to zone, and the real InteractZone / DeliveryManager / NPCCustomer code runs.
// What it proves: right house -> the customer takes the pizza (parented to its hold point, IsHeld false),
// faces the player, plays Wave once and returns to Idle; wrong house and "no pizza" -> nothing happens;
// the shop pickup takes the pizza back and the hold pose switches off; the second order works for the second customer.
// What it cannot prove: how the pose and the wave LOOK (arm clipping, pizza between the hands) or that the
// turn looks smooth. That needs a person watching the Game view.
public class NPCCustomerSandboxTests
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const int CaptureFps = 30;
    const int SettleFrames = 5;
    const int GreetingFrames = 150; // 5 s: turn + a 1.7 s wave clip + blend back to Idle
    const float FacingToleranceDegrees = 10f;
    // Empty ground between the walkers and the houses, away from every zone.
    const float OpenGroundX = -20f;
    const float MinPizzaWidth = 0.2f;
    const float MaxPizzaWidth = 0.6f;
    const int PoseBlendFrames = 15; // the pose fades at 5 weight/s: 1 s at most, 30 fps
    const int WalkFrames = 20;
    const float WalkStepMeters = 0.05f;
    const float MaxWristToHoldPoint = 0.5f;
    const float StableToleranceMeters = 0.01f;
    const string WalkStateName = "CharacterArmature|Walk";

    class Customer
    {
        public NPCCustomer Npc;
        public NPCHoldPose Pose;
        public Animator Animator;
        public Transform HoldPoint;
        public Transform Wrist; // right wrist: the hold pose moves it, the Wave clip does not
        public Vector3 IdleWrist;
        // Where the customer stands when nothing is going on with it; updated after its own greeting.
        public Quaternion RestRotation;
    }

    // The player's own arm pose (NPCHoldPose on the player in Sandbox_Viseth) and where its wrists rest without it.
    class PlayerRig
    {
        public Transform Root;
        public NPCHoldPose Pose;
        public Animator Animator;
        public Transform HoldPoint;
        public Transform WristLeft;
        public Transform WristRight;
        public Vector3 IdleLeft;
        public Vector3 IdleRight;
    }

    [UnityTest]
    public IEnumerator DeliveryLoop_TwoOrders_InSandboxViseth()
    {
        if (!System.IO.File.Exists(ScenePath)) Assert.Fail($"Scene not found: {ScenePath}");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        bool completed = false;
        Keyboard keyboard = null;
        bool addedKeyboard = false;
        // In a batch run the Game view never has focus, and the Input System would drop the fake key presses.
        InputSettings inputSettings = InputSystem.settings;
        InputSettings.BackgroundBehavior savedBackground = inputSettings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior = inputSettings.editorInputBehaviorInPlayMode;
        inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        NPCPlayTestSupport.Begin();
        try
        {
            yield return new EnterPlayMode(false);
            Time.captureFramerate = CaptureFps;

            keyboard = Keyboard.current;
            if (keyboard == null)
            {
                keyboard = InputSystem.AddDevice<Keyboard>();
                addedKeyboard = true;
            }

            InteractZone shop = FindZone(ZoneType.Shop, 0);
            InteractZone house1 = FindZone(ZoneType.House, 1);
            InteractZone house2 = FindZone(ZoneType.House, 2);
            PizzaPickUp pizza = shop.pizza;
            var movement = Object.FindFirstObjectByType<PlayerMovement>();
            Assert.IsNotNull(movement, "No player (PlayerMovement) in Sandbox_Viseth");
            var controller = movement.GetComponent<CharacterController>();
            Assert.IsNotNull(controller, "The player has no CharacterController on the PlayerMovement object");
            Assert.IsNotNull(shop.holdPoint, "Shop zone has no Hold Point; run Pizzaer/Setup Viseth Customer Test");

            yield return Wait(SettleFrames);
            PlayerRig player = FindPlayerRig(movement);
            AssertPlayerPoseOff(player, "Player before picking anything up");
            Customer c1 = FindCustomer(house1);
            Customer c2 = FindCustomer(house2);
            Vector3 pizzaStart = pizza.transform.position;

            // E at a house without carrying anything: nothing happens, the pizza stays where it was.
            yield return StandIn(controller, house1);
            yield return PressE(keyboard);
            AssertNothingTaken(c1, pizza, "E at House 1 with no pizza");
            Assert.AreEqual(pizzaStart.x, pizza.transform.position.x, 0.01f, "The pizza moved although nobody carried it");

            // Shop pickup, then the WRONG house first: the pizza stays with the player, customer 2 stays idle.
            yield return StandIn(controller, shop);
            yield return PressE(keyboard);
            Assert.IsTrue(pizza.IsHeld, "Shop E did not pick the pizza up");
            AssertCarriedByPlayer(pizza, controller, "Pizza carried by the player");
            yield return Wait(PoseBlendFrames);
            AssertPlayerHolding(player, "Player after the shop pickup");
            yield return AssertPlayerPoseStable(player, "Player standing still while carrying");
            yield return AssertPlayerPoseWhileWalking(player, controller, "Player walking while carrying");
            yield return StandIn(controller, house2);
            yield return PressE(keyboard);
            yield return Wait(SettleFrames);
            Assert.IsTrue(pizza.IsHeld, "Wrong house: the pizza should stay with the player");
            AssertNothingTaken(c2, pizza, "Delivery to the wrong house (order 1 is House 1)");
            AssertNothingTaken(c1, pizza, "Delivery to the wrong house (order 1 is House 1)");

            // Correct house: customer 1 takes it, faces the player, waves once, keeps holding it.
            yield return StandIn(controller, house1);
            yield return PressE(keyboard);
            AssertTaken(c1, pizza, "Delivery to House 1");
            yield return ObserveGreeting(c1, controller.transform);
            AssertHoldingPose(c1, "Customer 1 after the greeting");
            AssertPizzaSize(pizza, "Pizza held by customer 1");
            AssertPlayerPoseOff(player, "Player after delivering to House 1");
            c1.RestRotation = c1.Npc.transform.rotation;
            AssertNothingTaken(c2, pizza, "Customer 2 while customer 1 holds the pizza");

            // Shop pickup takes the pizza back; the arms return to idle.
            yield return StandIn(controller, shop);
            yield return PressE(keyboard);
            yield return Wait(SettleFrames * 3);
            Assert.IsTrue(pizza.IsHeld, "Shop E did not take the pizza back from customer 1");
            Assert.AreEqual(0, c1.HoldPoint.childCount, "Customer 1 still has the pizza in its hands");
            Assert.AreEqual(0f, c1.Pose.Weight, 0.001f, "Hold pose is still on after the pizza was taken away");
            Assert.AreEqual(c1.IdleWrist.z, WristInRoot(c1).z, 0.03f, "Customer 1's arm did not return to idle");

            // Second order: House 2 works for customer 2, customer 1 is not involved.
            yield return Wait(PoseBlendFrames);
            AssertPlayerHolding(player, "Player after the second shop pickup");
            yield return StandIn(controller, house2);
            yield return PressE(keyboard);
            AssertTaken(c2, pizza, "Delivery to House 2");
            yield return ObserveGreeting(c2, controller.transform);
            AssertHoldingPose(c2, "Customer 2 after the greeting");
            AssertPizzaSize(pizza, "Pizza held by customer 2");
            AssertNothingTaken(c1, pizza, "Customer 1 during the second delivery");
            AssertPlayerPoseOff(player, "Player after delivering to House 2");

            Assert.AreEqual(2, DeliveryManager.Instance.currentIndex, "Both orders should be delivered");
            completed = true;
        }
        finally
        {
            if (addedKeyboard && keyboard != null) InputSystem.RemoveDevice(keyboard);
            inputSettings.backgroundBehavior = savedBackground;
            inputSettings.editorInputBehaviorInPlayMode = savedEditorBehavior;
            Time.captureFramerate = 0;
            if (!completed && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            if (!completed) NPCPlayTestSupport.End();
        }
        yield return new ExitPlayMode();
        NPCPlayTestSupport.End();

        CollectionAssert.IsEmpty(NPCPlayTestSupport.Problems, "Errors or [NPC] warnings were logged during the run");
    }


    // ---- the player's hold pose ----

    static PlayerRig FindPlayerRig(PlayerMovement movement)
    {
        var pose = movement.GetComponent<NPCHoldPose>();
        Assert.IsNotNull(pose, "The player has no NPCHoldPose; run Pizzaer/Setup Viseth Player Hold Pose");
        Transform[] all = movement.GetComponentsInChildren<Transform>();
        var rig = new PlayerRig
        {
            Root = movement.transform,
            Pose = pose,
            Animator = movement.GetComponentInChildren<Animator>(),
            HoldPoint = pose.HoldPoint,
            WristLeft = all.First(t => t.name == "Wrist.L"),
            WristRight = all.First(t => t.name == "Wrist.R"),
        };
        rig.IdleLeft = rig.Root.InverseTransformPoint(rig.WristLeft.position);
        rig.IdleRight = rig.Root.InverseTransformPoint(rig.WristRight.position);
        return rig;
    }

    static Vector3 InPlayerSpace(PlayerRig p, Transform wrist) => p.Root.InverseTransformPoint(wrist.position);

    // Not carrying: no pose, and the left wrist is back where the animation alone puts it (the free arm of the idle pose).
    static void AssertPlayerPoseOff(PlayerRig p, string what)
    {
        Assert.AreEqual(0, p.HoldPoint.childCount, $"{what}: the player still has the pizza");
        Assert.AreEqual(0f, p.Pose.Weight, 0.001f, $"{what}: the player's hold pose is still on");
        Assert.AreEqual(0f, Vector3.Distance(p.IdleLeft, InPlayerSpace(p, p.WristLeft)), 0.05f, $"{what}: the left arm did not return to idle");
    }

    // Carrying: pose fully on, the left wrist has moved forward from idle, and both hands are around the hold point.
    static void AssertPlayerHolding(PlayerRig p, string what)
    {
        Assert.AreEqual(1, p.HoldPoint.childCount, $"{what}: the pizza is not in the player's hold point");
        Assert.AreEqual(1f, p.Pose.Weight, 0.001f, $"{what}: the player's hold pose is not fully on");
        Vector3 left = InPlayerSpace(p, p.WristLeft);
        Vector3 right = InPlayerSpace(p, p.WristRight);
        TestContext.Out.WriteLine($"{what}: wrists in player space L {left} R {right}; left moved {left.z - p.IdleLeft.z:F2} m forward");
        Assert.Greater(left.z - p.IdleLeft.z, 0.1f, $"{what}: the left arm did not move forward into the hold pose");
        Assert.Less(left.z - p.IdleLeft.z, 0.6f, $"{what}: the left arm moved implausibly far");
        AssertHandsInFrontOfChest(p, what);
    }

    // Hands at chest height in front of the body (not through it), close to where the pizza is.
    static void AssertHandsInFrontOfChest(PlayerRig p, string what)
    {
        foreach (Transform wrist in new[] { p.WristLeft, p.WristRight })
        {
            Vector3 local = InPlayerSpace(p, wrist);
            Assert.Greater(local.z, 0.15f, $"{what}: {wrist.name} is not in front of the chest ({local})");
            Assert.That(local.y, Is.InRange(0.8f, 1.4f), $"{what}: {wrist.name} is not at chest height ({local})");
            Assert.Less(Vector3.Distance(wrist.position, p.HoldPoint.position), MaxWristToHoldPoint, $"{what}: {wrist.name} is far from the hold point");
        }
    }

    // The offsets must not pile up: the wrists stay put while the pizza stays in the hands.
    static IEnumerator AssertPlayerPoseStable(PlayerRig p, string what)
    {
        Vector3 left = InPlayerSpace(p, p.WristLeft);
        Vector3 right = InPlayerSpace(p, p.WristRight);
        yield return Wait(60);
        Assert.AreEqual(1f, p.Pose.Weight, 0.001f, $"{what}: weight changed");
        Assert.AreEqual(0f, Vector3.Distance(left, InPlayerSpace(p, p.WristLeft)), StableToleranceMeters, $"{what}: the left wrist drifted (offsets piling up?)");
        Assert.AreEqual(0f, Vector3.Distance(right, InPlayerSpace(p, p.WristRight)), StableToleranceMeters, $"{what}: the right wrist drifted (offsets piling up?)");
    }

    // The test cannot press WASD, so it plays the Walk state and moves the CharacterController by hand,
    // which is what the pose sees while the real player walks.
    static IEnumerator AssertPlayerPoseWhileWalking(PlayerRig p, CharacterController controller, string what)
    {
        int walk = Animator.StringToHash(WalkStateName);
        Assert.IsTrue(p.Animator.HasState(0, walk), $"{what}: the player's controller has no '{WalkStateName}' state");
        for (int i = 0; i < WalkFrames; i++)
        {
            p.Animator.Play(walk, 0, i / (float)WalkFrames);
            controller.Move(controller.transform.forward * WalkStepMeters);
            yield return null;
            Assert.AreEqual(1f, p.Pose.Weight, 0.001f, $"{what}: the pose weight changed while walking");
            AssertHandsInFrontOfChest(p, $"{what} (frame {i})");
        }
    }

    // ---- scene lookup ----

    static InteractZone FindZone(ZoneType type, int houseNumber)
    {
        InteractZone zone = Object.FindObjectsByType<InteractZone>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(z => z.zoneType == type && (type == ZoneType.Shop || z.houseNumber == houseNumber));
        Assert.IsNotNull(zone, $"No {type} zone {houseNumber} in Sandbox_Viseth");
        return zone;
    }

    static Customer FindCustomer(InteractZone house)
    {
        NPCCustomer npc = Object.FindObjectsByType<NPCCustomer>(FindObjectsSortMode.None).FirstOrDefault(c => c.Zone == house);
        Assert.IsNotNull(npc, $"No active Customer found its zone '{house.name}'. Run Pizzaer/Setup Viseth Customer Test.");
        var c = new Customer
        {
            Npc = npc,
            Pose = npc.GetComponent<NPCHoldPose>(),
            Animator = npc.GetComponentInChildren<Animator>(),
            HoldPoint = npc.transform.Find("PizzaHoldPoint"),
            Wrist = npc.GetComponentsInChildren<Transform>().First(t => t.name == "Wrist.R"),
            RestRotation = npc.transform.rotation,
        };
        c.IdleWrist = WristInRoot(c);
        return c;
    }

    static Vector3 WristInRoot(Customer c) => c.Npc.transform.InverseTransformPoint(c.Wrist.position);

    // ---- simulated input ----

    static IEnumerator Wait(int frames)
    {
        for (int i = 0; i < frames; i++) yield return null;
    }

    // Walks the player (CharacterController.Move) into the zone's drop spot, or just in front of the zone when it
    // has none, and lets physics fire OnTriggerEnter. It first moves out into the open so the zone it leaves sees
    // the player go (OnTriggerExit); a plain teleport (disable, set position, enable) never fires OnTriggerExit,
    // so the old zone would still think the player is inside and answer the next E too.
    static IEnumerator StandIn(CharacterController player, InteractZone zone)
    {
        yield return MoveTo(player, new Vector3(OpenGroundX, 0f, 0f));
        Vector3 spot = zone.dropSpot != null ? zone.dropSpot.position : zone.transform.position + Vector3.back * 0.6f;
        yield return MoveTo(player, spot);
    }

    static IEnumerator MoveTo(CharacterController player, Vector3 target)
    {
        Vector3 delta = target - player.transform.position;
        delta.y = 0f;
        player.Move(delta);
        yield return Wait(SettleFrames);
    }

    // One frame with E down (wasPressedThisFrame is true in that frame's Update), then released.
    static IEnumerator PressE(Keyboard keyboard)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
    }

    // ---- checks ----

    static void AssertTaken(Customer c, PizzaPickUp pizza, string what)
    {
        Assert.AreEqual(c.HoldPoint, pizza.transform.parent, $"{what}: the pizza is not in the customer's hold point");
        Assert.IsFalse(pizza.IsHeld, $"{what}: IsHeld must stay false so the shop can take the pizza back");
    }

    static void AssertNothingTaken(Customer c, PizzaPickUp pizza, string what)
    {
        Assert.AreEqual(0, c.HoldPoint.childCount, $"{what}: the customer took the pizza");
        Assert.AreEqual(c.RestRotation, c.Npc.transform.rotation, $"{what}: the customer turned");
        Assert.AreEqual(0f, c.Pose.Weight, 0.001f, $"{what}: hold pose is on");
        Assert.IsFalse(c.Animator.GetCurrentAnimatorStateInfo(0).IsName("Wave"), $"{what}: the customer waved");
    }

    // Watches the customer for a few seconds: it must face the player, enter the Wave state exactly once,
    // and be back in Idle at the end.
    static IEnumerator ObserveGreeting(Customer c, Transform player)
    {
        int waveEntries = 0;
        bool wasWaving = false;
        float angleAtWave = -1f;
        for (int i = 0; i < GreetingFrames; i++)
        {
            yield return null;
            bool waving = c.Animator.GetCurrentAnimatorStateInfo(0).IsName("Wave");
            if (waving && !wasWaving)
            {
                waveEntries++;
                if (angleAtWave < 0f) angleAtWave = AngleToPlayer(c, player);
            }
            wasWaving = waving;
        }

        TestContext.Out.WriteLine($"{c.Npc.name}: waves={waveEntries}, angle to player when the wave started={angleAtWave:F1} deg");
        Assert.AreEqual(1, waveEntries, "The customer should wave exactly once");
        Assert.LessOrEqual(angleAtWave, FacingToleranceDegrees, "The customer did not face the player when it started waving");
        Assert.LessOrEqual(AngleToPlayer(c, player), FacingToleranceDegrees, "The customer is not facing the player");
        AnimatorStateInfo state = c.Animator.GetCurrentAnimatorStateInfo(0);
        Assert.IsTrue(state.IsName("Idle") && !c.Animator.IsInTransition(0), "The customer did not return to Idle after waving");
    }

    static float AngleToPlayer(Customer c, Transform player)
    {
        Vector3 to = player.position - c.Npc.transform.position;
        to.y = 0f;
        Vector3 forward = c.Npc.transform.forward;
        forward.y = 0f;
        return Vector3.Angle(forward, to);
    }

    // The pizza should look like a pizza box in hand, whoever holds it (about 0.35 m).
    static void AssertPizzaSize(PizzaPickUp pizza, string what)
    {
        Renderer[] renderers = pizza.GetComponentsInChildren<Renderer>();
        Assert.IsNotEmpty(renderers, $"{what}: the pizza has no renderer");
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        float width = Mathf.Max(bounds.size.x, bounds.size.z);
        TestContext.Out.WriteLine($"{what}: world width {width:F2} m");
        Assert.That(width, Is.InRange(MinPizzaWidth, MaxPizzaWidth), $"{what}: world width is {width:F2} m");
    }

    // The player's hold point sits in front of the body, below the head, and the pizza has a sane size.
    static void AssertCarriedByPlayer(PizzaPickUp pizza, CharacterController player, string what)
    {
        Vector3 local = player.transform.InverseTransformPoint(pizza.transform.position);
        TestContext.Out.WriteLine($"{what}: hold point in player space {local}");
        Assert.Less(local.y, player.height * 0.9f, $"{what}: held pizza is up at head height or above");
        Assert.Greater(local.y, 0.3f, $"{what}: held pizza is down at the feet");
        Assert.That(local.z, Is.InRange(0.1f, 1f), $"{what}: held pizza is not in front of the player");
        Assert.Less(Mathf.Abs(local.x), 0.5f, $"{what}: held pizza is off to the side");
        AssertPizzaSize(pizza, what);
    }

    // Holding the pizza: the pose is fully on, the pizza sits in the hold point, and the free (right) wrist
    // has moved forward from its idle spot and stays there (the offsets must not pile up frame after frame).
    static void AssertHoldingPose(Customer c, string what)
    {
        Assert.AreEqual(1f, c.Pose.Weight, 0.001f, $"{what}: hold pose is not fully on");
        Assert.AreEqual(1, c.HoldPoint.childCount, $"{what}: the pizza is not in the hands");
        Vector3 wrist = WristInRoot(c);
        TestContext.Out.WriteLine($"{c.Npc.name}: right wrist moved {wrist.z - c.IdleWrist.z:F2} m forward in the hold pose");
        Assert.Greater(wrist.z - c.IdleWrist.z, 0.1f, $"{what}: the arm did not move forward into the hold pose");
        Assert.Less(wrist.z - c.IdleWrist.z, 0.6f, $"{what}: the arm moved implausibly far (offsets piling up?)");
    }
}
#endif
