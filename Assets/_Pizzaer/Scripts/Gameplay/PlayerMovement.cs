using UnityEngine;
using UnityEngine.InputSystem;

// Handles the player's movement (Town, Town 2, Sandbox_Viseth):
//   - W A S D      walk (camera-relative)
//   - Left Shift   run
//
// The movement direction is ALWAYS relative to the camera's horizontal
// facing direction (where the camera points on the X/Z plane), so "W"
// moves you toward where the camera is looking.
//
// Requirements:
//   - A CharacterController on the same GameObject (added automatically).
//   - A Camera assigned to `cam` (or left null -> it uses Camera.main).
//   - An Animator (on this object or a child, e.g. FoodWorker) with the
//     parameters:  Speed (Float), IsGrounded (Bool)
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 3f;        // normal walk speed (m/s)
    public float runSpeed = 6f;         // speed while holding Left Shift
    public float rotationSpeed = 10f;   // how fast the body turns to face movement

    [Header("Gravity")]
    public float gravity = -9.81f;      // downward acceleration (m/s^2)

    [Header("Ground Check")]
    public float groundCheckDistance = 0.3f; // how far below the feet to look for ground
    public LayerMask groundMask = ~0;        // what counts as ground (everything by default)

    [Header("References")]
    public Camera cam;                   // the camera used for movement direction (optional)

    [Header("Animation")]
    public Animator animator;            // the Animator on the model (auto-found if left empty)
    public float speedDampTime = 0.1f;   // smoothing for the Speed parameter

    // Cached Animator parameter IDs (faster than using strings every frame).
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");

    CharacterController controller;      // Unity's built-in movement collider
    Vector3 velocity;                    // current vertical speed (gravity)

    bool isGrounded;                     // true when the ground check hits something below

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (cam == null) cam = Camera.main;
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void LateUpdate()
    {
        if (Keyboard.current == null) return;

        // Read WASD input into a 2D direction (x = left/right, y = forward/back).
        Vector2 move = Vector2.zero;
        if (Keyboard.current.wKey.isPressed) move.y += 1f;
        if (Keyboard.current.sKey.isPressed) move.y -= 1f;
        if (Keyboard.current.dKey.isPressed) move.x += 1f;
        if (Keyboard.current.aKey.isPressed) move.x -= 1f;
        move = Vector2.ClampMagnitude(move, 1f); // diagonal isn't faster than straight

        bool run = Keyboard.current.leftShiftKey.isPressed;
        float speed = run ? runSpeed : walkSpeed;

        // Build a world-space direction from the camera's horizontal facing.
        Vector3 dir;
        if (cam != null)
        {
            Vector3 forward = cam.transform.forward;
            Vector3 right = cam.transform.right;
            forward.y = 0f; right.y = 0f;      // flatten so we don't move up/down with the camera tilt
            forward.Normalize(); right.Normalize();
            dir = forward * move.y + right * move.x;
        }
        else
        {
            // No camera assigned -> fall back to world axes.
            dir = new Vector3(move.x, 0f, move.y);
        }

        // Horizontal movement + rotate the body to face where it's going.
        bool isMoving = move.sqrMagnitude > 0.01f && dir.sqrMagnitude > 0.0001f;
        Vector3 horizontalMove = Vector3.zero;
        if (isMoving)
        {
            horizontalMove = dir * speed;
            Quaternion target = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, rotationSpeed * Time.deltaTime);
        }

        // Ground check (reliable sphere cast, see CheckGrounded() below).
        isGrounded = CheckGrounded();

        // Stick to the ground so the controller doesn't "float" on slopes.
        if (isGrounded && velocity.y < 0f) velocity.y = -2f;

        // Scale-aware movement: walkSpeed/runSpeed are metres per second for a
        // scale-1 character, so a smaller/larger player covers proportionally less/more
        // ground. Only the horizontal displacement is scaled; gravity is not. The
        // Animator below keeps the NOMINAL speed (its Idle/Walk/Run thresholds are
        // tuned for 3 / 6). At scale 1 this is identical to the unscaled movement.
        float scale = Mathf.Max(transform.lossyScale.y, 0.0001f);

        // Apply gravity, then move horizontally + vertically in a single call.
        velocity.y += gravity * Time.deltaTime;
        Vector3 finalMove = (horizontalMove * scale + new Vector3(0f, velocity.y, 0f)) * Time.deltaTime;
        controller.Move(finalMove);

        // ---- Animation ----
        if (animator != null)
        {
            // Horizontal speed in m/s: 0 when idle, walkSpeed or runSpeed when moving.
            float currentSpeed = isMoving ? speed * move.magnitude : 0f;
            animator.SetFloat(SpeedHash, currentSpeed, speedDampTime, Time.deltaTime);
            animator.SetBool(IsGroundedHash, isGrounded);
        }
    }

    // Casts a small sphere downward from the body center to detect ground.
    // More reliable than controller.isGrounded (which flickers false while
    // running, on slopes, or the frame you start falling).
    bool CheckGrounded()
    {
        Vector3 origin = transform.position + controller.center;
        return Physics.SphereCast(
            origin,
            controller.radius * 0.9f,
            Vector3.down,
            out _,
            controller.height * 0.5f - controller.radius + groundCheckDistance,
            groundMask);
    }
}