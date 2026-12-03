using UnityEngine;

public class animalStats : MonoBehaviour
{
    private gameController gameController;

    public string nameTag;
    public int age;
    public int gender; // 0 is Male, 1 is Female
    public float scale;

    public float stamina;
    public float maxStamina = 100; 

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
    public float turnSharpness;

    public float wanderRadius;
    public float foodRadius;
    public float dangerRadius;

    public animalStats[] parents;
    public animalStats[] children;

    public float attractiveness;
    public bool lookingForMate;
    public animalStats currentMate;

    public bool isSick;
    public bool isDead;

    public void Initialize(gameController controller)
    {
        gameController = controller;
    }

    public void setStats(int ID, int prefabID)
    {
        stamina = maxStamina;
        hunger = maxHunger;
        thirst = maxThirst;

        attractiveness = 10;

        switch (ID)
        {
            case 0: // Random Deer
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                scale = 1;
                gender = prefabID;
                gameController.deerCount += 1;
                break;
            case 1: // Adult Male Deer
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                scale = 1;
                gender = 0;
                gameController.deerCount += 1;
                break;
            case 2: // Adult Female Deer
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                scale = 1;
                gender = 1;
                gameController.deerCount += 1;
                break;
            case 3: // Baby Deer 
                nameTag = "Deer #" + gameController.deerCount;
                age = 0;
                scale = .6f;
                gender = Random.Range(0, 2);
                gameController.deerCount += 1;
                break;
            case 4: // Random Wolf
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                scale = .5f;
                gender = Random.Range(0, 2);
                gameController.wolfCount += 1;
                break;
            case 5: // Adult Male Wolf
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                scale = .5f;
                gender = 0;
                gameController.wolfCount += 1;
                break;
            case 6: // Adult Female Wolf
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                scale = .5f;
                gender = 1;
                gameController.wolfCount += 1;
                break;
            case 7: // Baby Wolf 
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 0;
                scale = .3f;
                gender = Random.Range(0, 2);
                gameController.wolfCount += 1;
                break;
        }
    }
}
