using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;

    [Header("Position")]
    public float distance = 4f;
    public float height = 2f;
    public float positionSmoothTime = 0.15f;

    [Header("Rotation")]
    public float rotationSmoothTime = 0.08f;

    private Vector3 positionVelocity;

    void LateUpdate()
    {
        if (!target) return;

        // Desired camera position
        Vector3 offset =
            -target.forward * distance +
            Vector3.up * height;

        Vector3 desiredPosition = target.position + offset;

        // Smooth position
        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref positionVelocity,
            positionSmoothTime
        );

        // Smooth rotation
        Vector3 lookTarget = target.position + Vector3.up * 1.2f;
        Quaternion targetRotation = Quaternion.LookRotation(
            lookTarget - transform.position
        );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            rotationSmoothTime
        );
    }
}
