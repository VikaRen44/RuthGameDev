using UnityEngine;

public class Spinner : MonoBehaviour
{
    void Update()
    {
    // Spins the coin 100 degrees per second around the Up axis
    transform.Rotate(Vector3.up * 200 * Time.deltaTime);
    }

}
