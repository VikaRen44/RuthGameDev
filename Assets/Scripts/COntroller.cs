using UnityEngine;
using KinematicCharacterController;

public class Controller : MonoBehaviour, ICharacterController
{
    [Header("Components")]
    public Animator anim;
    public Transform cameraTransform;

    [Header("Movement")]
    public float moveSpeed = 10f;
    public float rotationSpeed = 12f;

    [Header("Jump")]
    public float jumpSpeed = 5.5f;
    public float gravity = -40f;
    public float fallGravityMultiplier = 1.8f;
    public float maxFallSpeed = -30f;

    public float jumpBufferTime = 0.15f;
    public float coyoteTime = 0.15f;
    public float jumpCutMultiplier = 0.25f;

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

        if (anim)
            anim.SetFloat("Speed", moveInput.magnitude);

        if (Input.GetKeyDown(KeyCode.Space))
        {
            jumpBufferCounter = jumpBufferTime;
            isJumpHeld = true;
        }

        if (Input.GetKeyUp(KeyCode.Space))
            isJumpHeld = false;
    }

    // ✅ KCC-CORRECT COIN PICKUP
    public void AfterCharacterUpdate(float deltaTime)
    {
        Vector3 pickupCenter =
            motor.TransientPosition + Vector3.up * pickupHeightOffset;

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

    // --- MOVEMENT ---
    public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
    {
        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;

        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDirection =
            camForward * moveInput.z +
            camRight * moveInput.x;

        if (moveDirection.sqrMagnitude > 0.001f)
            moveDirection.Normalize();

        Vector3 horizontalVelocity = moveDirection * moveSpeed;

        if (motor.GroundingStatus.IsStableOnGround)
            coyoteCounter = coyoteTime;
        else
            coyoteCounter -= deltaTime;

        jumpBufferCounter -= deltaTime;

        float yVel = currentVelocity.y;

        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            yVel = jumpSpeed;
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
        }
        else if (!motor.GroundingStatus.IsStableOnGround)
        {
            float gMul = yVel > 0f ? 1f : fallGravityMultiplier;
            yVel += gravity * gMul * deltaTime;

            if (!isJumpHeld && yVel > 0f)
                yVel *= jumpCutMultiplier;
        }
        else
        {
            yVel = -2f;
        }

        yVel = Mathf.Max(yVel, maxFallSpeed);

        currentVelocity = new Vector3(
            horizontalVelocity.x,
            yVel,
            horizontalVelocity.z
        );
    }

    public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
    {
        if (moveInput.sqrMagnitude > 0.001f)
        {
            Vector3 camForward = cameraTransform.forward;
            Vector3 camRight = cameraTransform.right;

            camForward.y = 0f;
            camRight.y = 0f;

            Vector3 lookDir =
                camForward * moveInput.z +
                camRight * moveInput.x;

            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(lookDir);
                currentRotation = Quaternion.Slerp(
                    currentRotation,
                    target,
                    deltaTime * rotationSpeed
                );
            }
        }
    }

    public void OnDiscreteCollisionDetected(Collider coll) { }
    public void BeforeCharacterUpdate(float deltaTime) { }
    public void PostGroundingUpdate(float deltaTime) { }

    public bool CanBeStableOnCollider(Collider coll)
    {
        return Vector3.Angle(Vector3.up, motor.GroundingStatus.GroundNormal)
               <= maxSlopeAngle;
    }

    public bool IsColliderValidForCollisions(Collider coll) => true;
    public void OnGroundHit(Collider coll, Vector3 normal, Vector3 point, ref HitStabilityReport report) { }
    public void OnMovementHit(Collider coll, Vector3 normal, Vector3 point, ref HitStabilityReport report) { }
    public void ProcessHitStabilityReport(
        Collider coll,
        Vector3 normal,
        Vector3 point,
        Vector3 velocity,
        Quaternion rotation,
        ref HitStabilityReport report) { }

    // 🟡 VISUAL DEBUG (VERY IMPORTANT)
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
