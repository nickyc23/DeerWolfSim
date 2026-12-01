using UnityEngine;

public class animalStats : MonoBehaviour
{
    private gameController gameController;

    public string nameTag;
    public int age;
    public int gender; // 0 is Male, 1 is Female
    public float scale;

    public float health;
    public float maxHealth = 100; 

    public float hunger;
    public float maxHunger = 100;
    public float hungerSpeed;
    public float hungerFloor;

    public float thirst;
    public float maxThirst = 100;
    public float thirstSpeed;
    public float thirstFloor;

    public float moveSpeedModifier;
    public float turnSpeed;

    public float foodRadius;
    public float dangerRadius;

    public animalStats[] parents;

    public bool isSick;
    public bool isDead;

    public void Initialize(gameController controller)
    {
        gameController = controller;
    }

    public void setStats(int ID, int prefabID)
    {
        health = maxHealth;

        switch (ID)
        {
            case 0: // Random Deer
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                gender = prefabID;
                gameController.deerCount += 1;
                break;
            case 1: // Adult Male Deer
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                gender = 0;
                gameController.deerCount += 1;
                break;
            case 2: // Adult Female Deer
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                gender = 1;
                gameController.deerCount += 1;
                break;
            case 3: // Baby Deer 
                nameTag = "Deer #" + gameController.deerCount;
                age = 0;
                gender = Random.Range(0, 2);
                gameController.deerCount += 1;
                break;
            case 4:
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                gender = Random.Range(0, 2);
                gameController.wolfCount += 1;
                break;
        }
    }
}
