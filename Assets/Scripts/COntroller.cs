using UnityEngine;
using KinematicCharacterController;

public class Controller : MonoBehaviour, ICharacterController
{
    [Header("Components")]
    public Animator anim;
    public Transform cameraTransform;

    [Header("Movement")]
    public float walkSpeed = 2f;
    public float sprintMultiplier = 2f;
    public float rotationSpeed = 12f;

    [Header("Jump")]
    [Tooltip("Initial upward velocity when jump starts.")]
    public float jumpForce = 8f;

    [Tooltip("Gravity while rising.")]
    public float upwardGravity = -16f;

    [Tooltip("Gravity while falling.")]
    public float downwardGravity = -28f;

    [Tooltip("Maximum downward velocity.")]
    public float maxFallSpeed = -25f;

    [Tooltip("Extra downward stick force while grounded.")]
    public float groundedYVelocity = -2f;

    public float jumpBufferTime = 0.15f;
    public float coyoteTime = 0.15f;

    [Tooltip("If jump is released early, upward velocity is reduced by this multiplier once.")]
    [Range(0.1f, 1f)]
    public float jumpCutMultiplier = 0.5f;

    [Header("Slope Settings")]
    public float maxSlopeAngle = 20f;

    [Header("Coin Pickup")]
    public float pickupRadius = 1.2f;
    public float pickupHeightOffset = 1f;

    private KinematicCharacterMotor motor;
    private Vector3 moveInput;

    private float jumpBufferCounter;
    private float coyoteCounter;

    private bool isJumpHeld;
    private bool isSprinting;

    // New jump state
    private bool jumpRequested;
    private bool jumpConsumed;
    private bool jumpCutApplied;

    void Awake()
    {
        motor = GetComponent<KinematicCharacterMotor>();
        motor.CharacterController = this;

        if (!anim)
            anim = GetComponentInChildren<Animator>();

        if (!cameraTransform && Camera.main)
            cameraTransform = Camera.main.transform;
    }

    void Update()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        moveInput = Vector3.ClampMagnitude(new Vector3(h, 0f, v), 1f);

        isSprinting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        float animSpeed = moveInput.magnitude * (isSprinting ? sprintMultiplier : 1f);
        if (anim)
            anim.SetFloat("Speed", animSpeed);

        if (Input.GetKeyDown(KeyCode.Space))
        {
            jumpBufferCounter = jumpBufferTime;
            jumpRequested = true;
            isJumpHeld = true;
        }

        if (Input.GetKeyUp(KeyCode.Space))
        {
            isJumpHeld = false;
        }
    }

    public void BeforeCharacterUpdate(float deltaTime)
    {
        if (motor.GroundingStatus.IsStableOnGround)
        {
            coyoteCounter = coyoteTime;
            jumpConsumed = false;
            jumpCutApplied = false;
        }
        else
        {
            coyoteCounter -= deltaTime;
        }

        if (jumpBufferCounter > 0f)
            jumpBufferCounter -= deltaTime;
    }

    public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
    {
        if (!cameraTransform)
        {
            currentVelocity = Vector3.zero;
            return;
        }

        // Camera-relative movement
        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;

        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDirection = (camForward * moveInput.z) + (camRight * moveInput.x);
        if (moveDirection.sqrMagnitude > 0.001f)
            moveDirection.Normalize();

        float currentMoveSpeed = walkSpeed * (isSprinting ? sprintMultiplier : 1f);
        Vector3 horizontalVelocity = moveDirection * currentMoveSpeed;

        float yVel = currentVelocity.y;

        bool canUseBufferedJump = jumpBufferCounter > 0f;
        bool canUseCoyote = coyoteCounter > 0f;
        bool canJump = canUseBufferedJump && canUseCoyote && !jumpConsumed;

        // Start jump
        if (canJump)
        {
            yVel = jumpForce;

            jumpConsumed = true;
            jumpRequested = false;
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
            jumpCutApplied = false;

            // VERY IMPORTANT: prevents snap-back to ground
            motor.ForceUnground();
        }
        else
        {
            // Gravity handling
            if (motor.GroundingStatus.IsStableOnGround)
            {
                // Keep character gently grounded
                if (yVel < 0f)
                    yVel = groundedYVelocity;
            }
            else
            {
                if (yVel > 0f)
                {
                    // Rising
                    yVel += upwardGravity * deltaTime;

                    // Apply jump cut once when player releases jump early
                    if (!isJumpHeld && !jumpCutApplied)
                    {
                        yVel *= jumpCutMultiplier;
                        jumpCutApplied = true;
                    }
                }
                else
                {
                    // Falling
                    yVel += downwardGravity * deltaTime;
                }
            }
        }

        if (yVel < maxFallSpeed)
            yVel = maxFallSpeed;

        currentVelocity = new Vector3(
            horizontalVelocity.x,
            yVel,
            horizontalVelocity.z
        );
    }

    public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
    {
        if (!cameraTransform) return;

        if (moveInput.sqrMagnitude > 0.001f)
        {
            Vector3 camForward = cameraTransform.forward;
            Vector3 camRight = cameraTransform.right;

            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 lookDir = (camForward * moveInput.z) + (camRight * moveInput.x);

            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(lookDir);
                currentRotation = Quaternion.Slerp(currentRotation, target, deltaTime * rotationSpeed);
            }
        }
    }

    public void AfterCharacterUpdate(float deltaTime)
    {
        Vector3 pickupCenter = motor.TransientPosition + Vector3.up * pickupHeightOffset;
        Collider[] hits = Physics.OverlapSphere(pickupCenter, pickupRadius);

        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("coin"))
            {
                Debug.Log("Coin collected!");
                Destroy(hit.gameObject);
            }
        }
    }

    public void PostGroundingUpdate(float deltaTime) { }

    public bool CanBeStableOnCollider(Collider coll)
    {
        return true;
    }

    public bool IsColliderValidForCollisions(Collider coll) => true;

    public void OnGroundHit(Collider coll, Vector3 normal, Vector3 point, ref HitStabilityReport report) { }

    public void OnMovementHit(Collider coll, Vector3 normal, Vector3 point, ref HitStabilityReport report) { }

    public void OnDiscreteCollisionDetected(Collider coll) { }

    public void ProcessHitStabilityReport(
        Collider coll,
        Vector3 normal,
        Vector3 point,
        Vector3 velocity,
        Quaternion rotation,
        ref HitStabilityReport report)
    { }

    void OnDrawGizmosSelected()
    {
        if (motor == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            motor.TransientPosition + Vector3.up * pickupHeightOffset,
            pickupRadius
        );
    }
}