using DeerWolfSim;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using static UnityEngine.UI.Image;

public class DeerBehavior : MonoBehaviour
{
    private gameController gameController;
    private DayNightCycle cycle;
    private animalStats stats;

    private float moveSpeed;
    private float radiusOfSatisfaction;

    private Vector3 currentDirection;
    private float rotationSpeed = 360;
    private float turnSpeed = 2f;
    private float turnSharpness = 1f;

    private float wanderRadius;

    public Transform myTransform;
    public Collider myCollider;
    public Vector3 targetTransform = Vector3.zero;

    [SerializeField] private Rigidbody rb;
    private Vector3 avoidanceDirection = Vector3.zero;

    [SerializeField] private Animator animator;

    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private LayerMask deerLayer;
    [SerializeField] private LayerMask foodLayer;
    [SerializeField] private LayerMask waterLayer;
    [SerializeField] private LayerMask obstacleLayer;

    private float rayDistance = 3f;
    private float rayAngle = 20f;

    private RaycastHit forwardHitInfo;
    private RaycastHit leftHitInfo;
    private RaycastHit rightHitInfo;
    private RaycastHit FLHitInfo;
    private RaycastHit FRHitInfo;

    private bool forwardHit;
    private bool leftHit;
    private bool rightHit;
    private bool FLHit;
    private bool FRHit;

    private bool noDetect = true;
    private bool randDir = true;
    int randomDirection;

    private float enemyDetectionRadius = 10f;
    private float mateDetectionRadius = 20f;
    private float foodDetectionRadius = 10f;

    private Collider[] enemies = new Collider[20];
    private Collider[] deer = new Collider[40];
    private Collider[] foodInRange = new Collider[20];
    private Collider[] waterInRange = new Collider[5];

    //private float enemyDetectionTimer;

    public MovementState mState;
    public BehaviorState bState;
    public NavigationState nState;

    private Coroutine wanderingCoroutine;
    private Coroutine matingCoroutine;
    private Coroutine eatingCoroutine;
    private Coroutine drinkingCoroutine;

    public bool canWander = false;
    public bool isMating = false;
    public bool isEating = false;
    public bool isDrinking = false;
    [SerializeField] private GameObject babyDeerPrefab;

    private float runTimer = 0;
    private float jukeTimer = 0;
    Quaternion jukeAngle = Quaternion.identity;

    private bool deathStarted;

    void Start()
    {
        gameController = FindAnyObjectByType<gameController>();
        cycle = FindAnyObjectByType<DayNightCycle>();

        mState = MovementState.Idle;
        bState = BehaviorState.Default;
        nState = NavigationState.Default;

        stats = gameObject.GetComponent<animalStats>();

        myTransform = transform;
        myCollider = gameObject.GetComponent<Collider>();
        wanderRadius = 12f;

        //base Walk Speed = 2f
        //base Run Speed = 8f
        moveSpeed = 2f;
        radiusOfSatisfaction = .5f;
        currentDirection = myTransform.forward;

        jukeTimer = Random.Range(2, 5);
    }

    void Update()
    {
        if (stats.isDead || deathStarted)
        {
            if (!deathStarted)
            {
                deathStarted = true;
                stopMating();
                stopEating();
                StopAllCoroutines();
                targetTransform = Vector3.zero;
                stats.lookingForMate = false;
                stats.currentMate = null;
                mState = MovementState.Idle;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                animator.SetBool("IsEating", false);
                animator.SetBool("IsDead", true);
            }
            return;
        }

        rb.angularVelocity = Vector3.zero;

        ObstacleDetection();

        StartCoroutine(EnemyDetection());

        //enemyDetectionTimer += Time.deltaTime;

        //if (enemyDetectionTimer >= .25f)
        //{
        //    enemyDetectionTimer = 0f;
        //    StartCoroutine(EnemyDetection());
        //}

        animator.SetBool("IsEating", isEating || isDrinking);
        if (isEating || isDrinking)
        {
            stopWandering();
            rb.linearVelocity = Vector3.zero;
            mState = MovementState.Idle;
            animator.SetInteger("MoveState", 0);
            return;
        }

        if (!stats.isHungry && bState == BehaviorState.Hungry)
        {
            bState = BehaviorState.Default;
            targetTransform = Vector3.zero;
            rb.linearVelocity = Vector3.zero;
            mState = MovementState.Idle;
        }

        if (!stats.isThirsty && bState == BehaviorState.Thirsty)
        {
            bState = BehaviorState.Default;
            targetTransform = Vector3.zero;
            rb.linearVelocity = Vector3.zero;
            mState = MovementState.Idle;
        }

        if (bState == BehaviorState.Mating)
        {
            radiusOfSatisfaction = 1.5f;
        }
        else
        {
            radiusOfSatisfaction = .5f;
        }

        if (stats.currentMate != null)
        {
            stats.lookingForMate = false;

            transform.Rotate(Vector3.up * 720f * Time.deltaTime);
        }

        if (stats.lookingForMate && !stats.isHungry && !stats.isThirsty)
        {
            MateDetection();
        }

        //if (stats.isHungry && !stats.isExhausted && eatingCoroutine == null)
        //{
        //    //Debug.Log("calling FoodDetection");
        //    FoodDetection();
        //}

        //if (stats.isThirsty && !stats.isExhausted && drinkingCoroutine == null)
        //{
        //    Debug.Log("calling DrinkDetection");
        //    DrinkDetection();
        //}

        if (stats.isHungry && !stats.isExhausted && !isDrinking)
        {
            if (drinkingCoroutine != null)
                stopDrinking();

            if (eatingCoroutine == null)
                FoodDetection();
        }
        else if (stats.isThirsty && !stats.isExhausted && !isEating)
        {
            if (eatingCoroutine != null)
                stopEating();

            if (drinkingCoroutine == null)
                DrinkDetection();
        }
        

        if (bState == BehaviorState.Default && canWander)
        {
            bState = BehaviorState.Wandering;
            wanderingCoroutine = StartCoroutine(Wandering());
        }

        if (bState == BehaviorState.Mating || bState == BehaviorState.Hungry || bState == BehaviorState.Thirsty)
        {
            nState = NavigationState.Seeking;
        }
        else
        {
            nState = NavigationState.Default;
        }

        if (bState != BehaviorState.Default)
        {
            RunKinematicArrive();
        }

        if (mState == MovementState.Running && stats.isExhausted)
        {
            mState = MovementState.Walking;
        }

        if (mState == MovementState.Running)
        {
            stats.isRunning = true;
        }
        else
        {
            stats.isRunning = false;
        }

            if (mState == MovementState.Running)
        {
            animator.SetInteger("MoveState", 2);
            moveSpeed = 8f;
            rotationSpeed = 180f;

            runTimer += Time.deltaTime;

            if (runTimer >= 1 && stats.stamina != 0)
            {
                runTimer = 0;
                stats.stamina--;
            }
        }
        else if (mState == MovementState.Walking)
        {
            animator.SetInteger("MoveState", 1);
            moveSpeed = 2f;
            //rotationSpeed = 360f;
        }
        else
        {
            animator.SetInteger("MoveState", 0);
        }
    }

    public void RunKinematicArrive()
    {
        if (targetTransform == Vector3.zero)
        {
            return;
        }

        // Create vector from character to target
        Vector3 towardsTarget = targetTransform - myTransform.position;
        towardsTarget.y = 0f;

        // Check to see if the character is close enough to the target
        if (towardsTarget.magnitude < radiusOfSatisfaction)
        {
            // Close enough to stop
            rb.linearVelocity = Vector3.zero;
            targetTransform = Vector3.zero;
            mState = MovementState.Idle;

            if (bState != BehaviorState.Mating && bState != BehaviorState.Hungry && bState != BehaviorState.Thirsty)
            {
                bState = BehaviorState.Default;
            }
            currentDirection = myTransform.forward;
            return;
        }

        // Normalize vector so we only use the direction
        towardsTarget.Normalize();

        // Combine target movement with obstacle avoidance
        CalculateAvoidance();

        Vector3 moveDirection = towardsTarget;

        moveDirection.Normalize();

        // Make sure our desired direction is valid
        if (moveDirection == Vector3.zero)
        {
            return;
        }

        // Initialize currentDirection if necessary
        if (currentDirection == Vector3.zero)
        {
            currentDirection = moveDirection;
        }

        currentDirection = Vector3.RotateTowards(currentDirection, moveDirection, turnSpeed * Time.deltaTime, 0f);
        currentDirection.y = 0f;
        currentDirection.Normalize();

        // Face the target
        Quaternion targetRotation = Quaternion.LookRotation(currentDirection);

        // original turn speed = .1f
        myTransform.rotation = Quaternion.RotateTowards(myTransform.rotation, targetRotation, rotationSpeed * Time.deltaTime);


        // Move along our forward vector (the direction we're facing)
        //rb.linearVelocity = currentDirection *= moveSpeed;
        rb.linearVelocity = currentDirection * moveSpeed;
    }

    private IEnumerator Wandering()
    {
        //Debug.Log("Wandering Start");

        float waitTime = Random.Range(3f, 10f);

        yield return new WaitForSeconds(waitTime);

        //Debug.Log("Waited for Seconds: " + waitTime);

        Vector2 randomOffset = Random.insideUnitCircle.normalized * wanderRadius;

        targetTransform = new Vector3(myTransform.position.x + randomOffset.x, myTransform.position.y, myTransform.position.z + randomOffset.y);

        mState = MovementState.Walking;
    }

    private void stopWandering()
    {
        if (wanderingCoroutine != null)
        {
            StopCoroutine(wanderingCoroutine);
            wanderingCoroutine = null;
        }
    }
    private void stopMating()
    {
        if (matingCoroutine != null)
        {
            StopCoroutine(matingCoroutine);
            matingCoroutine = null;
        }
        var partner = stats.currentMate;
        stats.currentMate = null;
        isMating = false;
        if (bState == BehaviorState.Mating) bState = BehaviorState.Default;
        if (partner == null) return;
        stats.lookingForMate = !stats.isDead;
        var partnerBehavior = partner.GetComponent<DeerBehavior>();
        if (partner.currentMate != stats) return;
        partner.currentMate = null;
        partner.lookingForMate = !partner.isDead;
        if (partnerBehavior != null)
        {
            partnerBehavior.stopMating();
            if (!partner.isDead) partnerBehavior.bState = BehaviorState.Default;
        }
    }

    private IEnumerator EnemyDetection()
    {
        // Checks in a radius around the deer for wolves
        int enemyCount = Physics.OverlapSphereNonAlloc(transform.position, enemyDetectionRadius, enemies, enemyLayer);

        // If there are wolves:
        if (enemyCount > 0)
        {
            stopWandering();
            stopMating();
            stopEating();
            stopDrinking();
            StopAllCoroutines();

            bState = BehaviorState.Afraid;

            // Still moves away if exhausted, but only walks
            if (!stats.isExhausted)
            {
                mState = MovementState.Running;
            }

            Vector3 fleeDirection = Vector3.zero;

            // Combines the positions of all wolves relative to the deer and runs in the average opposite direction
            for (int i = 0; i < enemyCount; i++)
            {
                Collider enemy = enemies[i];

                Vector3 difference = transform.position - enemy.transform.position;
                difference.y = 0f;
                fleeDirection += difference;
            }

            // Allows the deer to move more erratically 
            if (fleeDirection != Vector3.zero)
            {
                fleeDirection.Normalize();

                if (mState == MovementState.Running)
                {
                    jukeTimer -= Time.deltaTime;

                    if (jukeTimer <= 0)
                    {
                        float randomAngle = Random.Range(-180, 180);

                        jukeAngle = Quaternion.Euler(0, randomAngle, 0);

                        jukeTimer = Random.Range(1, 5);
                    }
                }
                else
                {
                    jukeAngle = Quaternion.identity;
                    jukeTimer = Random.Range(1, 5);
                }
                

                fleeDirection = jukeAngle * fleeDirection;

                targetTransform = transform.position + fleeDirection * enemyDetectionRadius;
            }

            yield return null;
        }
        else
        {
            if (bState == BehaviorState.Afraid)
            {
                // Continues moving away from wolves for 2 seconds after exiting range
                yield return new WaitForSeconds(2);
                //bState = BehaviorState.Default;
            }
        }
    }

    private void MateDetection()
    {
        Debug.Log("Detecting Mates");

        if (stats.lookingForMate && bState != BehaviorState.Afraid && bState != BehaviorState.Hungry && bState != BehaviorState.Thirsty)
        {
            List<Collider> suitors = new List<Collider> { };

            int deerCount = Physics.OverlapSphereNonAlloc(transform.position, mateDetectionRadius, deer, deerLayer);

            Debug.Log("Deer count: " + deerCount);

            if (deerCount > 1)
            {
                for (int i = 0; i < deerCount;i++)
                {
                    Collider suitor = deer[i];

                    animalStats sStats = suitor != null ? suitor.GetComponentInParent<animalStats>() : null;
                    if (sStats == null || sStats.isDead) continue;
                    Debug.Log("Nearby Deer: " + sStats.nameTag);

                    if (!sStats.isDead && (sStats.gender != stats.gender) && sStats.lookingForMate)
                    {
                        Debug.Log("Suitable Deer: " + sStats.nameTag);
                        suitors.Add(suitor);
                    }
                }

                if (suitors.Count > 0)
                {
                    Collider mostAttractive = null;
                    float maxAttract = 0;

                    foreach (Collider suitor in suitors)
                    {
                        animalStats sStats = suitor != null ? suitor.GetComponentInParent<animalStats>() : null;
                        if (sStats == null || sStats.isDead) continue;

                        if (sStats.attractiveness > maxAttract)
                        {
                            maxAttract = sStats.attractiveness;
                            mostAttractive = suitor;
                            Debug.Log("Attractive Deer: " + sStats.nameTag);
                        }
                    }

                    if (mostAttractive != null)
                    {
                        stopWandering();
                        bState = BehaviorState.Mating;
                        Debug.Log("Attractive Deer: " + mostAttractive.GetComponentInParent<animalStats>().nameTag);

                        if (!isMating)
                        {
                            mState = MovementState.Walking;

                            if (noDetect)
                            {
                                targetTransform = mostAttractive.transform.position;
                            }

                            //Debug.Log((myTransform.position - mostAttractive.transform.position).sqrMagnitude);

                            if ((myTransform.position - mostAttractive.transform.position).sqrMagnitude <= 2.3f)
                            {
                                Debug.Log("isMating");
                                isMating = true;
                                stats.currentMate = mostAttractive.GetComponentInParent<animalStats>();

                                if (stats.gender == 1)
                                {
                                    matingCoroutine = StartCoroutine(SpawnChildren(mostAttractive.GetComponentInParent<animalStats>()));
                                }
                            }
                        }

                    }
                }
            }
        }
    }

    private void FoodDetection()
    {
        if (!stats.isHungry || isEating || isDrinking)
            return;

        if (stats.isHungry)
        {
            int foodCount = Physics.OverlapSphereNonAlloc(transform.position, foodDetectionRadius, foodInRange, foodLayer);

            if (foodCount > 0)
            {
                Debug.Log("Detecting food in range");

                float minDistance = 100;
                Collider foodTarget = null;

                for (int i = 0; i < foodCount; i++)
                {
                    Collider food = foodInRange[i];
                    HabitatResource foodResource = food != null ? food.GetComponentInParent<HabitatResource>() : null;

                    if (foodResource == null || !foodResource.isActiveAndEnabled || foodResource.IsDepleted || foodResource.Kind != HabitatResource.ResourceKind.Grass)
                    {
                        continue;
                    }

                    float distance = Vector3.Distance(myTransform.position, food.transform.position);


                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        foodTarget = food;
                    }
                }

                if (foodTarget != null)
                {
                    stopWandering();
                    bState = BehaviorState.Hungry;

                    if (!isEating)
                    {
                        mState = MovementState.Walking;

                        if (noDetect)
                        {
                            targetTransform = foodTarget.transform.position;
                        }

                        //Debug.Log((myTransform.position - mostAttractive.transform.position).sqrMagnitude);

                        Vector3 foodDistance = myTransform.position - foodTarget.transform.position;
                        foodDistance.y = 0f;

                        if (foodDistance.sqrMagnitude <= 1f)
                        {
                            Debug.Log("isEating");
                            isEating = true;
                            eatingCoroutine = StartCoroutine(Eat(foodTarget));
                        }
                    }
                }
            }
            else
            {
                Debug.Log("No food in range");
            }
        }
        
    }

    private void DrinkDetection()
    {
        if (!stats.isThirsty || isDrinking || isEating)
            return;

        if (stats.isThirsty)
        {
            int pondCount = Physics.OverlapSphereNonAlloc(transform.position, foodDetectionRadius, waterInRange, waterLayer);

            if (pondCount > 0)
            {
                Debug.Log("Detecting water in range");

                float minDistance = 100;
                Collider pondTarget = null;
                HabitatResource holdResource = null;

                for (int i = 0; i < pondCount; i++)
                {
                    Collider water = waterInRange[i];
                    HabitatResource waterResource = water != null ? water.GetComponentInParent<HabitatResource>() : null;

                    if (waterResource == null || !waterResource.isActiveAndEnabled || waterResource.IsDepleted || waterResource.Kind != HabitatResource.ResourceKind.Water)
                    {
                        continue;
                    }

                    float distance = Vector3.Distance(myTransform.position, water.transform.position);

                    if (holdResource == null)
                    {
                        if (distance < minDistance)
                        {
                            minDistance = distance;
                            pondTarget = water;
                            holdResource = waterResource;
                        }
                    }
                    else
                    {
                        if (waterResource.Amount >= holdResource.Amount)
                        {
                            if (distance < minDistance)
                            {
                                minDistance = distance;
                                pondTarget = water;
                                holdResource = waterResource;
                            }
                        }
                    }
                    
                }

                if (pondTarget != null)
                {
                    stopWandering();
                    bState = BehaviorState.Thirsty;

                    if (!isDrinking)
                    {
                        mState = MovementState.Walking;

                        if (noDetect)
                        {
                            targetTransform = pondTarget.ClosestPoint(myTransform.position);
                        }

                        Vector3 waterDistance = myTransform.position - pondTarget.ClosestPoint(myTransform.position);
                        waterDistance.y = 0f;

                        if (waterDistance.sqrMagnitude <= .5f)
                        {
                            Debug.Log("isDrinking");
                            isDrinking = true;
                            drinkingCoroutine = StartCoroutine(Drink(pondTarget));
                        }
                    }
                }
            }
            else
            {
                Debug.Log("No drink in range");
            }
        }

    }

    private void ObstacleDetection()
    {
        // Starting position of the rays (slightly above the ground)
        Vector3 rayOrigin = myTransform.position + (Vector3.up * 1.3f); // + (myTransform.forward * .8f);

        // Calculate the three ray directions
        Vector3 forwardDirection = myTransform.forward;
        Vector3 leftDirection = Quaternion.Euler(0f, -rayAngle, 0f) * forwardDirection;
        Vector3 rightDirection = Quaternion.Euler(0f, rayAngle, 0f) * forwardDirection;
        Vector3 FLDirection = Quaternion.Euler(0f, -rayAngle/2, 0f) * forwardDirection;
        Vector3 FRDirection = Quaternion.Euler(0f, rayAngle/2, 0f) * forwardDirection;

        if (bState == BehaviorState.Mating)
        {
            obstacleLayer &= ~(1 << LayerMask.NameToLayer("Deer"));
        }
        else if (bState == BehaviorState.Thirsty)
        {
            obstacleLayer &= ~(1 << LayerMask.NameToLayer("Ponds"));
        }
        else
        {
            obstacleLayer |= (1 << LayerMask.NameToLayer("Deer"));
            obstacleLayer |= (1 << LayerMask.NameToLayer("Ponds"));
        }

        // Cast the three rays
        forwardHit = Physics.Raycast(rayOrigin, forwardDirection, out forwardHitInfo, rayDistance, obstacleLayer);
        leftHit = Physics.Raycast(rayOrigin, leftDirection, out leftHitInfo, rayDistance, obstacleLayer);
        rightHit = Physics.Raycast(rayOrigin, rightDirection, out rightHitInfo, rayDistance, obstacleLayer);
        FLHit = Physics.Raycast(rayOrigin, FLDirection, out FLHitInfo, rayDistance, obstacleLayer);
        FRHit = Physics.Raycast(rayOrigin, FRDirection, out FRHitInfo, rayDistance, obstacleLayer);

        // Display the rays in the Scene view
        Debug.DrawRay(rayOrigin, forwardDirection * rayDistance, forwardHit ? Color.red : Color.green);
        Debug.DrawRay(rayOrigin, leftDirection * rayDistance, leftHit ? Color.red : Color.green);
        Debug.DrawRay(rayOrigin, rightDirection * rayDistance, rightHit ? Color.red : Color.green);
        Debug.DrawRay(rayOrigin, FLDirection * rayDistance, FLHit ? Color.red : Color.green);
        Debug.DrawRay(rayOrigin, FRDirection * rayDistance, FRHit ? Color.red : Color.green);

    }

    private void CalculateAvoidance()
    {
        // No obstacle directly ahead means no avoidance is necessary
        if (!forwardHit && !leftHit && !rightHit && !FLHit && !FRHit)
        {
            noDetect = true;
            randDir = true;
            return;
        }

        noDetect = false;

        // Determine available space on each side
        float leftClearance =
            (leftHit ? leftHitInfo.distance : rayDistance) +
            (FLHit ? FLHitInfo.distance : rayDistance);

        float rightClearance =
            (rightHit ? rightHitInfo.distance : rayDistance) +
            (FRHit ? FRHitInfo.distance : rayDistance);

        // Choose the direction with more available space
        if (leftClearance > rightClearance)
        {
            AlterDirection(-1);
            return;
        }
        else if (rightClearance > leftClearance)
        {
            AlterDirection(1);
            return;
        }
        else
        //if (!leftHit && !rightHit && !FLHit && !FRHit)
        {
            if (randDir)
            {
                randomDirection = Random.value < 0.5f ? -1 : 1;
                randDir = false;
            }

            AlterDirection(randomDirection);
        }
    }

    private void AlterDirection(int e)
    {
        Vector3 directionToTarget = targetTransform - myTransform.position;
        float originalDistance = directionToTarget.magnitude;

        Vector3 rotatedDirection = Quaternion.Euler(0f, turnSharpness * e, 0f) * directionToTarget;

        if (nState == NavigationState.Default)
        {
            rotatedDirection = rotatedDirection.normalized * (originalDistance + 0);
        }

        targetTransform = myTransform.position + rotatedDirection;
    }

    private IEnumerator SpawnChildren(animalStats partner)
    {
        DeerBehavior partnerBehavior = partner != null ? partner.GetComponentInParent<DeerBehavior>() : null;

        yield return new WaitForSeconds(5);

        if (stats.isDead || partner == null || partner.isDead || partnerBehavior == null)
        {
            stopMating();
            yield break;
        }

        stats.currentMate = null;
        partner.currentMate = null;

        stats.lookingForMate = false;
        stats.matingTimer = 3;

        partner.lookingForMate = false;
        partner.matingTimer = 1;

        bState = BehaviorState.Default;
        partnerBehavior.bState = BehaviorState.Default;

        isMating = false;
        partnerBehavior.isMating = false;

        CreateChild(partner);
    }

    private void CreateChild(animalStats partner)
    {
        Vector3 mother = myTransform.position;
        Vector3 father = partner.transform.position;

        Vector3 spawnPosition = Vector3.Lerp(mother, father, .5f);

        float randomYRotation = Random.Range(0f, 360f);
        Quaternion randomRotation = Quaternion.Euler(0f, randomYRotation, 0f);

        GameObject baby = Instantiate(babyDeerPrefab, spawnPosition, randomRotation);
        animalStats babyStats = baby.GetComponent<animalStats>();

        babyStats.Initialize(gameController, cycle);
        babyStats.setStats(3);

        baby.transform.localScale = new Vector3(babyStats.scale, babyStats.scale, babyStats.scale);
        //DeerWolfSim.HabitatAnimalBounds.Inherit(baby, gameObject);

        stats.children.Add(babyStats);
        partner.children.Add(babyStats);

        babyStats.parents.Add(stats);
        babyStats.parents.Add(partner);
    }

    [ContextMenu("Start Eating")]
    public void StartEating()
    {
        if (!Application.isPlaying || stats == null || stats.isDead) return;
        stopWandering();
        stopMating();
        targetTransform = Vector3.zero;
        //bState = BehaviorState.Hungry;
    }

    [ContextMenu("Stop Eating")]
    public void stopEating()
    {
        if (eatingCoroutine != null)
        {
            StopCoroutine(eatingCoroutine);
            eatingCoroutine = null;
        }
        isEating = false;
        bState = BehaviorState.Default;
        targetTransform = Vector3.zero;
    }

    [ContextMenu("Stop Drinking")]
    public void stopDrinking()
    {
        if (drinkingCoroutine != null)
        {
            StopCoroutine(drinkingCoroutine);
            drinkingCoroutine = null;
        }
        isDrinking = false;
        bState = BehaviorState.Default;
        targetTransform = Vector3.zero;
    }

    private IEnumerator Eat(Collider food)
    {
        HabitatResource foodResource = food != null ? food.GetComponentInParent<HabitatResource>() : null;

        yield return new WaitForSeconds(5);

        // Another animal may have finished this resource during the wait.
        if (stats != null && !stats.isDead && food != null && foodResource != null
            && foodResource.Kind == HabitatResource.ResourceKind.Grass)
        {
            float capacity = foodResource.Capacity;
            float consumed = foodResource.Consume(capacity);
            stats.hunger = Mathf.Min(stats.maxHunger, stats.hunger + 30f * consumed / capacity);
        }

        eatingCoroutine = null;
        stopEating();
    }

    private IEnumerator Drink(Collider water)
    {
        HabitatResource waterResource = water != null ? water.GetComponentInParent<HabitatResource>() : null;

        yield return new WaitForSeconds(5);

        if (stats != null && !stats.isDead && water != null && waterResource != null
            && waterResource.Kind == HabitatResource.ResourceKind.Water)
        {
            float consumed = waterResource.Consume(Mathf.Max(0, stats.maxThirst - stats.thirst));
            stats.thirst = Mathf.Min(stats.maxThirst, stats.thirst + consumed);
            stats.isThirsty = stats.thirst <= stats.maxThirst * stats.thirstFloor;
        }

        drinkingCoroutine = null;
        stopDrinking();
    }

    [ContextMenu("Die")]
    public void Die()
    {
        if (Application.isPlaying && stats != null) stats.isDead = true;
    }
}


