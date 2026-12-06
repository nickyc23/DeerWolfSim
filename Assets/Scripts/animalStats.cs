using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using DeerWolfSim;
using static UnityEngine.Rendering.DebugUI;

public class animalStats : MonoBehaviour
{
    private gameController gameController;
    private animalStats self;

    private DayNightCycle cycle;

    public string species;
    public string nameTag;
    public int age;
    public int gender; // 0 is Male, 1 is Female
    public float scale;

    public float stamina;
    public float maxStamina = 10; 

    public float hunger;
    public float maxHunger = 100;
    public float hungerSpeed;
    public float hungerFloor = .7f; // percentage

    public float thirst;
    public float maxThirst = 100;
    public float thirstSpeed;
    public float thirstFloor = .7f; // percentage

    public float moveSpeedModifier;
    public float turnSpeed;
    public float turnSharpness;

    public float wanderRadius;
    public float foodRadius;
    public float dangerRadius;

    public List<animalStats> parents = new List<animalStats>();
    public List<animalStats> children = new List<animalStats>();

    [System.NonSerialized] public float attractiveness;
    public bool lookingForMate;
    public animalStats currentMate;
    public int matingTimer = 1;

    [SerializeField] private GameObject adultPrefab;
    [SerializeField] private GameObject maleCorpsePrefab;
    [SerializeField] private GameObject femaleCorpsePrefab;
    [Min(0)] [SerializeField] private float corpseDelay = 2.4f;
    private bool corpseStarted;

    public bool isHungry = false;
    public bool isThirsty = false;
    public bool isMature;
    public bool isSick = false;
    public bool isDead = false;
    public bool isRunning = false;

    public float exhaustionTimer = 0;
    public bool isExhausted = false;

    public float sickModifier = 1;

    private int oldAgeThreshold;
    public void Initialize(gameController controller, DayNightCycle dayNightCycle = null)
    {
        gameController = controller;
        if (cycle != null) cycle.DayChanged -= OnDayChanged;
        cycle = dayNightCycle;
        if (cycle == null)
            foreach (var candidate in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == gameObject.scene) { cycle = candidate; break; }
        self = this;

        if (cycle != null) cycle.DayChanged += OnDayChanged;

        DeerWolfSim.SimulationAudio.PlayPlacement();
    }

    private void OnDayChanged(long day)
    {
        if (isDead) return;
        age++;

        int sickCheck = Random.Range(1, 21);

        if (sickCheck == 1)
        {
            isSick = true;
        }

        if (matingTimer > 0)
        {
            matingTimer--;
        }
        if (matingTimer <= 0)
        {
            lookingForMate = true;
        }
    }

    private void ReduceValue()
    {
        hunger -= (40f / 360f) * Time.deltaTime;
        thirst -= (70f / 360f) * Time.deltaTime;
    }

    private void Update()
    {
        if (isDead) return;

        ReduceValue();

        if (stamina == 0 && !isExhausted)
        {
            isExhausted = true;
        }

        if (isExhausted)
        {
            exhaustionTimer += Time.deltaTime;

            if (exhaustionTimer >= 2)
            {
                exhaustionTimer = 0;
                stamina++;
            }
        }
        else if (!isExhausted && !isRunning)
        {
            exhaustionTimer += Time.deltaTime;

            if (exhaustionTimer >= 1)
            {
                exhaustionTimer = 0;
                
                if (stamina < maxStamina * sickModifier)
                {
                    stamina++;
                }
            }
        }

        if (isExhausted & stamina == maxStamina * sickModifier)
        {
            isExhausted = false;
        }

        if (hunger <= maxHunger * hungerFloor)
        {
            isHungry = true;
            Debug.Log("is Hungry");
        }
        else
        {
            isHungry = false;
        }

        if (thirst <= maxThirst * thirstFloor)
        {
            isThirsty = true;
        }
        else
        {
            isThirsty = false;
        }

        if (age >= 5 && !isMature)
        {
            isMature = true;
            GrowUp();
        }

        if (hunger > maxHunger)
        {
            hunger = maxHunger;
        }

        if (thirst > maxThirst)
        {
            thirst = maxThirst;
        }

        if (hunger <= 0) isDead = true;
        if (thirst <= 0) isDead = true;

        if (age > oldAgeThreshold) isDead = true;

        if (isSick)
        {
            sickModifier = .5f;
        }
        else
        {
            sickModifier = 1;
        }

        if (stamina > maxStamina * sickModifier)
        {
            stamina = maxStamina * sickModifier;
        }
    }

    public void setStats(int ID, int prefabID = 0, animalStats nself = null)
    {
        switch (ID)
        {
            case 0: // Random Deer
                species = "Deer";
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                scale = 1;
                gender = prefabID;
                gameController.deerCount += 1;
                isMature = true;
                oldAgeThreshold = 13;
                break;
            case 1: // Adult Male Deer
                species = "Deer";
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                scale = 1;
                gender = 0;
                gameController.deerCount += 1;
                isMature = true;
                oldAgeThreshold = 13;
                break;
            case 2: // Adult Female Deer
                species = "Deer";
                nameTag = "Deer #" + gameController.deerCount;
                age = 5;
                scale = 1;
                gender = 1;
                gameController.deerCount += 1;
                isMature = true;
                oldAgeThreshold = 13;
                break;
            case 3: // Baby Deer 
                species = "Deer";
                nameTag = "Deer #" + gameController.deerCount;
                age = 0;
                scale = .6f;
                gender = Random.Range(0, 2);
                gameController.deerCount += 1;
                isMature = false;
                oldAgeThreshold = 13;
                break;
            case 4: // Random Wolf
                species = "Wolf";
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                scale = .5f;
                gender = Random.Range(0, 2);
                gameController.wolfCount += 1;
                isMature = true;
                oldAgeThreshold = 8;
                break;
            case 5: // Adult Male Wolf
                species = "Wolf";
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                scale = .5f;
                gender = 0;
                gameController.wolfCount += 1;
                isMature = true;
                oldAgeThreshold = 8;
                break;
            case 6: // Adult Female Wolf
                species = "Wolf";
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 5;
                scale = .5f;
                gender = 1;
                gameController.wolfCount += 1;
                isMature = true;
                oldAgeThreshold = 8;
                break;
            case 7: // Baby Wolf 
                species = "Wolf";
                nameTag = "Wolf #" + gameController.wolfCount;
                age = 0;
                scale = .3f;
                gender = Random.Range(0, 2);
                gameController.wolfCount += 1;
                isMature = false;
                oldAgeThreshold = 8;
                break;
            case 8: //Baby M deer to Adult M Deer
                {
                    species = nself.species;
                    nameTag = nself.nameTag;
                    age = nself.age;
                    gender = 0;
                    scale = 1;
                    isMature = true;

                    stamina = nself.stamina;
                    maxStamina = nself.maxStamina;

                    hunger = nself.hunger;
                    maxHunger = nself.maxHunger;
                    hungerSpeed = nself.hungerSpeed;
                    hungerFloor = nself.hungerFloor;

                    thirst = nself.thirst;
                    maxThirst = nself.maxThirst;
                    thirstSpeed = nself.thirstSpeed;
                    thirstFloor = nself.thirstFloor;

                    moveSpeedModifier = nself.moveSpeedModifier;
                    turnSpeed = nself.turnSpeed;
                    turnSharpness = nself.turnSharpness;

                    wanderRadius = nself.wanderRadius;
                    foodRadius = nself.foodRadius;
                    dangerRadius = nself.dangerRadius;

                    parents = nself.parents;
                    children = nself.children;

                    attractiveness = nself.attractiveness;

                    isHungry = nself.isHungry;
                    isThirsty = nself.isThirsty;
                    isSick = nself.isSick;
                    sickModifier = nself.sickModifier;
                    oldAgeThreshold = nself.oldAgeThreshold;

                    maleCorpsePrefab = nself.maleCorpsePrefab;
                    femaleCorpsePrefab = nself.femaleCorpsePrefab;

                    return;
                }
        }

        stamina = maxStamina;
        hunger = maxHunger;
        thirst = maxThirst;

        attractiveness = 10;
    }

    // LateUpdate lets the animal behavior stop movement/mating before replacement.
    private void LateUpdate()
    {
        if (isDead && !corpseStarted) StartCoroutine(ReplaceWithCorpse());
    }

    [ContextMenu("Die (Play Mode)")]
    public void Die()
    {
        if (Application.isPlaying) isDead = true;
    }

    private IEnumerator ReplaceWithCorpse()
    {
        corpseStarted = true;
        var prefab = gender == 1 || !isMature ? femaleCorpsePrefab : maleCorpsePrefab;
        if (prefab == null)
        {
            Debug.LogError("Assign both corpse prefabs on this animal's stats.", this);
            yield break;
        }
        // Let the death animation finish before replacing the animal.
        if (corpseDelay > 0) yield return new WaitForSeconds(corpseDelay);

        var corpse = Instantiate(prefab, transform.position, transform.rotation, transform.parent);
        corpse.transform.localScale = transform.localScale;
        // Preserve the scene too, including unparented animals in additive scenes.
        if (corpse.scene != gameObject.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(corpse, gameObject.scene);

        // These lists already contain animalStats; no GetComponent or placeholders needed.
        foreach (var child in children)
            if (child != null) child.parents.RemoveAll(relative => relative == null || relative == this);
        foreach (var parent in parents)
            if (parent != null) parent.children.RemoveAll(relative => relative == null || relative == this);
        children.Clear();
        parents.Clear();

        if (gameController == null) gameController = FindAnyObjectByType<gameController>();
        if (gameController != null && gameController.selectedCreature == gameObject)
            gameController.DeselectCreature();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (cycle != null) cycle.DayChanged -= OnDayChanged;
    }

    public void GrowUp()
    {
        if (isDead) return;
        isMature = true;
        if (species == "Deer")
        {
            if (gender == 1)
            {
                scale = 1;
                transform.localScale = new Vector3(scale, scale, scale);
            }
            else if (gender == 0)
            {
                GameObject adult = Instantiate(
                    adultPrefab,
                    transform.position,
                    transform.rotation);

                animalStats newStats = adult.GetComponent<animalStats>();

                newStats.Initialize(gameController, cycle);
                newStats.setStats(8, 0, self);
                adult.transform.localScale = Vector3.one * newStats.scale;
                //DeerWolfSim.HabitatAnimalBounds.Inherit(adult, gameObject);

                if (parents.Count != 0 )
                {
                    foreach (animalStats parent in parents)
                    {
                        if (parent == null) continue;
                        int index = parent.children.IndexOf(self);

                        if (index >= 0) parent.children[index] = newStats;
                    }
                }

                if (gameController != null && gameController.selectedCreature == gameObject)
                {
                    gameController.selectedCreature = adult;
                    gameController.selectedStats = newStats;
                }

                Destroy(gameObject);
            }
        }
        else if (species == "Wolf")
        {
            scale = .5f;
            transform.localScale = new Vector3(scale, scale, scale);
        }
        //GetComponent<DeerWolfSim.HabitatAnimalBounds>()?.RefreshRadius();
    }
}
