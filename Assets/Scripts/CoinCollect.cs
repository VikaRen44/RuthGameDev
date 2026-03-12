using UnityEngine;

public class CoinCollect : MonoBehaviour
{
    void Start()
    {
        Debug.Log("CoinCollect running on: " + gameObject.name);
    }
    
    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("Something entered trigger: " + other.name);

        if (other.CompareTag("Player"))
        {
            Debug.Log("Player detected");

            if (ScoreManager.Instance != null)
            {
                Debug.Log("Calling AddScore()");
                ScoreManager.Instance.AddScore(1);
            }
            else
            {
                Debug.LogError("ScoreManager.Instance is NULL");
            }

            Destroy(gameObject);
        }
    }
}