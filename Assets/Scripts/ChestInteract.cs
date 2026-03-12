using UnityEngine;

public class Chest : MonoBehaviour
{
    public LevelLoader levelLoader;

    private bool playerNearby;
    private bool opened;

    void Update()
    {
        if (playerNearby && !opened && Input.GetKeyDown(KeyCode.E))
        {
            // Check if player collected enough coins
            if (ScoreManager.Instance != null && ScoreManager.Instance.HasReachedTarget())
            {
                opened = true;

                Animator anim = GetComponent<Animator>();
                if (anim != null)
                {
                    anim.SetTrigger("Open");
                }

                levelLoader.CompleteLevel();
            }
            else
            {
                Debug.Log("You need to collect all coins before opening the chest!");
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerNearby = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerNearby = false;
        }
    }
}