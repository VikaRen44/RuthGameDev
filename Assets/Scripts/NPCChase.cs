using UnityEngine;

public class SimpleNPCChase : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public Transform npcMesh;

    [Header("Detection")]
    public float detectionRange = 15f;
    public float loseRange = 25f;

    [Header("Movement")]
    public float roamSpeed = 2f;
    public float chaseSpeed = 4f;
    public float rotationSpeed = 5f;

    [Header("Roaming")]
    public float roamRadius = 10f;
    public float roamTimer = 3f;

    private Vector3 roamTarget;
    private float timer;
    private bool chasing;

    // NEW: reference to CharacterController
    private CharacterController controller;

    void Start()
    {
        // NEW: get CharacterController on this object
        controller = GetComponent<CharacterController>();

        PickNewRoamPoint();
    }

    void Update()
    {
        float distance = Vector3.Distance(transform.position, player.position);

        // Detect player
        if (distance < detectionRange)
            chasing = true;

        // Lose player
        if (distance > loseRange)
            chasing = false;

        if (chasing)
        {
            ChasePlayer();
        }
        else
        {
            Roam();
        }
    }

    void ChasePlayer()
    {
        Vector3 direction = (player.position - transform.position).normalized;
        direction.y = 0;

        RotateNPC(direction);

        // CHANGED: use CharacterController instead of transform
        controller.Move(direction * chaseSpeed * Time.deltaTime);
    }

    void Roam()
    {
        timer += Time.deltaTime;

        Vector3 direction = (roamTarget - transform.position).normalized;
        direction.y = 0;

        RotateNPC(direction);

        // CHANGED: use CharacterController instead of transform
        controller.Move(direction * roamSpeed * Time.deltaTime);

        if (Vector3.Distance(transform.position, roamTarget) < 1f || timer > roamTimer)
        {
            PickNewRoamPoint();
        }
    }

    void PickNewRoamPoint()
    {
        timer = 0;

        Vector2 random = Random.insideUnitCircle * roamRadius;

        roamTarget = new Vector3(
            transform.position.x + random.x,
            transform.position.y,
            transform.position.z + random.y
        );
    }

    void RotateNPC(Vector3 direction)
    {
        if (direction == Vector3.zero) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );
    }
}