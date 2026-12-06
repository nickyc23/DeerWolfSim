using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class WolfBehavior : MonoBehaviour
{
    private gameController gameController;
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

    [SerializeField] private LayerMask wolfLayer;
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

    private float mateDetectionRadius = 20f;
    private float foodDetectionRadius = 20f;

    private Collider[] wolves = new Collider[20];
    private Collider[] deer = new Collider[40];
    private Collider[] foodInRange = new Collider[5];
    private Collider[] waterInRange = new Collider[5];

    public MovementState mState;
    public BehaviorState bState;
    public NavigationState nState;

    private Coroutine wanderingCoroutine;
    private Coroutine matingCoroutine;

    public bool canWander = false;
    public bool isMating = false;
    public bool isEating = false;

    private DeerBehavior selectedDeer;
    private float chaseStartDistance = 8f;
    private float attackDistance = 2f;
    private float runTimer = 0;

    [SerializeField] private GameObject babyWolfPrefab;

    void Start()
    {
        gameController = FindAnyObjectByType<gameController>();

        mState = MovementState.Idle;
        bState = BehaviorState.Default;
        nState = NavigationState.Default;

        stats = gameObject.GetComponent<animalStats>();

        myTransform = transform;
        myCollider = gameObject.GetComponent<Collider>();
        wanderRadius = 12f;

        //base Walk Speed = 3f
        //base Run Speed = ?f
        moveSpeed = 3f;
        radiusOfSatisfaction = .5f;
        currentDirection = myTransform.forward;
    }

    private bool deathStarted;

    void Update()
    {
        if (stats.isDead || deathStarted)
        {
            if (!deathStarted)
            {
                deathStarted = true;
                stopMating();
                StopAllCoroutines();
                stats.lookingForMate = false;
                isEating = false;
                targetTransform = Vector3.zero;
                mState = MovementState.Idle;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                animator.applyRootMotion = false;
                animator.SetBool("IsDead", true);
            }
            return;
        }
        rb.angularVelocity = Vector3.zero;

        ObstacleDetection();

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

        if (stats.isHungry && !stats.isExhausted)
        {
            FoodDetection();
        }

        if (bState == BehaviorState.Default && canWander)
        {
            bState = BehaviorState.Wandering;
            wanderingCoroutine = StartCoroutine(Wandering());
        }

        if (bState == BehaviorState.Mating || bState == BehaviorState.Hungry)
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

        if (mState == MovementState.Running)
        {
            stats.isRunning = true;
        }
        else
        {
            stats.isRunning = false;
        }

        if (mState == MovementState.Running && stats.isExhausted)
        {
            bState = BehaviorState.Wandering;
            mState = MovementState.Walking;
        }

        if (mState == MovementState.Running)
        {
            animator.SetInteger("MoveState", 2);
            moveSpeed = 8.1f;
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
            Debug.Log("Reached destination");

            // Close enough to stop
            rb.linearVelocity = Vector3.zero;
            targetTransform = Vector3.zero;
            mState = MovementState.Idle;

            if (bState != BehaviorState.Mating && bState != BehaviorState.Hungry)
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
            Debug.Log("Wandering Stopped (hopefully)");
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
        var partnerBehavior = partner.GetComponent<WolfBehavior>();
        if (partner.currentMate != stats) return;
        partner.currentMate = null;
        partner.lookingForMate = !partner.isDead;
        if (partnerBehavior != null)
        {
            partnerBehavior.stopMating();
            if (!partner.isDead) partnerBehavior.bState = BehaviorState.Default;
        }
    }

    private void MateDetection()
    {
        //Debug.Log("Detecting Mates");

        if (stats.lookingForMate && bState != BehaviorState.Afraid && bState != BehaviorState.Hungry)
        {
            List<Collider> suitors = new List<Collider> { };

            int wolfCount = Physics.OverlapSphereNonAlloc(transform.position, mateDetectionRadius, wolves, wolfLayer);

            Debug.Log("Wolf count: " + wolfCount);

            if (wolfCount > 1)
            {
                for (int i = 0; i < wolfCount; i++)
                {
                    Collider suitor = wolves[i];

                    animalStats sStats = suitor.GetComponentInParent<animalStats>();
                    Debug.Log("Nearby Wolves: " + sStats.nameTag);

                    if ((sStats.gender != stats.gender) && sStats.lookingForMate)
                    {
                        Debug.Log("Suitable Wolf: " + sStats.nameTag);
                        suitors.Add(suitor);
                    }
                }

                if (suitors.Count > 0)
                {
                    Collider mostAttractive = null;
                    float maxAttract = 0;

                    foreach (Collider suitor in suitors)
                    {
                        animalStats sStats = suitor.GetComponentInParent<animalStats>();

                        if (sStats.attractiveness > maxAttract)
                        {
                            maxAttract = sStats.attractiveness;
                            mostAttractive = suitor;
                            Debug.Log("Attractive Wolf: " + sStats.nameTag);
                        }
                    }

                    if (mostAttractive != null)
                    {
                        stopWandering();
                        bState = BehaviorState.Mating;
                        Debug.Log("Attractive Wolf: " + mostAttractive.GetComponentInParent<animalStats>().nameTag);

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

    private void ObstacleDetection()
    {
        // Starting position of the rays (slightly above the ground)
        Vector3 rayOrigin = myTransform.position + (Vector3.up * 1.3f); // + (myTransform.forward * .8f);

        // Calculate the three ray directions
        Vector3 forwardDirection = myTransform.forward;
        Vector3 leftDirection = Quaternion.Euler(0f, -rayAngle, 0f) * forwardDirection;
        Vector3 rightDirection = Quaternion.Euler(0f, rayAngle, 0f) * forwardDirection;
        Vector3 FLDirection = Quaternion.Euler(0f, -rayAngle / 2, 0f) * forwardDirection;
        Vector3 FRDirection = Quaternion.Euler(0f, rayAngle / 2, 0f) * forwardDirection;

        if (bState == BehaviorState.Mating)
        {
            obstacleLayer &= ~(1 << LayerMask.NameToLayer("Wolf"));
        }
        else
        {
            obstacleLayer |= (1 << LayerMask.NameToLayer("Wolf"));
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

        // Check whether any ray detected an obstacle
        //if (forwardHit || leftHit || rightHit)
        //{
        //    Debug.Log("Obstacle detected!");
        //}
        //else
        //{
        //    Debug.Log("No obstacles detected.");
        //}
    }

    private void FoodDetection()
    {
        float weakestStat = 100;
        animalStats weakest = null;

        int deerCount = Physics.OverlapSphereNonAlloc(transform.position, foodDetectionRadius, deer, deerLayer);

        if (deerCount > 0)
        {
            Debug.Log("Detecting deer in range");

            for (int i = 0; i < deerCount; i++)
            {
                Collider prey = deer[i];

                if (prey.GetComponentInParent<DeerBehavior>() == selectedDeer)
                {
                    continue;
                }

                animalStats preyStats = prey.GetComponentInParent<animalStats>();

                float weightedWeakness = preyStats.stamina;
                if (!preyStats.isMature)
                {
                    weightedWeakness += 5;
                }

                if (weightedWeakness < weakestStat)
                {
                    weakestStat = weightedWeakness;
                    weakest = preyStats;
                }
                else if (weightedWeakness == weakestStat)
                {
                    if (preyStats.isMature && !weakest.isMature)
                    {
                        weakestStat = weightedWeakness;
                        weakest = preyStats;
                    }
                }
            }

            if (weakest != null && selectedDeer == null)
            {
                selectedDeer = weakest.GetComponentInParent<DeerBehavior>();
            }
            else if (selectedDeer != null)
            {
                if (weakestStat < selectedDeer.GetComponentInParent<animalStats>().stamina && weakestStat < stats.stamina)
                {
                    selectedDeer = weakest.GetComponentInParent<DeerBehavior>();
                }
            }
            else
            {
                return;
            }

            if (selectedDeer != null)
            {
                stopWandering();
                bState = BehaviorState.Hungry;
                mState = MovementState.Running;

                if ((myTransform.position - selectedDeer.transform.position).sqrMagnitude <= attackDistance)
                {
                    selectedDeer.GetComponentInParent<animalStats>().isDead = true;
                }
                else if ((myTransform.position - selectedDeer.transform.position).sqrMagnitude <= chaseStartDistance)
                {
                    targetTransform = selectedDeer.transform.position;
                }
                else
                {
                    if (noDetect)
                    {
                        if(selectedDeer.mState == MovementState.Running)
                        {
                            targetTransform = selectedDeer.targetTransform;
                        }
                        else
                        {
                            targetTransform = selectedDeer.transform.position;
                        }
                    }
                }
            }
        }
        else
        {
            Debug.Log("No deer in range");

            if (selectedDeer != null)
            {
                selectedDeer = null;
            }
        }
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
        WolfBehavior partnerBehavior = partner.GetComponentInParent<WolfBehavior>();

        yield return new WaitForSeconds(5);

        if (stats.isDead || partner == null || partner.isDead || partnerBehavior == null)
        {
            stopMating();
            yield break;
        }

        stats.currentMate = null;
        partner.currentMate = null;

        partner.lookingForMate = true;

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

        GameObject baby = Instantiate(babyWolfPrefab, spawnPosition, randomRotation);
        animalStats babyStats = baby.GetComponent<animalStats>();

        babyStats.Initialize(gameController);
        babyStats.setStats(7);

        baby.transform.localScale = new Vector3(babyStats.scale, babyStats.scale, babyStats.scale);
        //DeerWolfSim.HabitatAnimalBounds.Inherit(baby, gameObject);

        stats.children.Add(babyStats);
        partner.children.Add(babyStats);

        babyStats.parents.Add(stats);
        babyStats.parents.Add(partner);
    }
}


