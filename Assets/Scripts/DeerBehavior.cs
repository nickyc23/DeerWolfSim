using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using static UnityEngine.UI.Image;

public class DeerBehavior : MonoBehaviour
{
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
    [SerializeField] private LayerMask obstacleLayer;

    private float rayDistance = 3f;
    private float rayAngle = 20f;

    private RaycastHit forwardHitInfo;
    private RaycastHit leftHitInfo;
    private RaycastHit rightHitInfo;

    private bool forwardHit;
    private bool leftHit;
    private bool rightHit;

    private bool noDetect = true;
    int randomDirection;

    private float enemyDetectionRadius = 10f;
    private float mateDetectionRadius = 20f;
    private float foodDetectionRadius = 10f;

    private Collider[] enemies = new Collider[20];
    private Collider[] deer = new Collider[40];
    private Collider[] foodInRange = new Collider[20];

    public MovementState mState;
    public BehaviorState bState;
    public NavigationState nState;

    private Coroutine wanderingCoroutine;

    public bool canWander = false;
    private bool isMating = false;
    private bool deathStarted;

    [ContextMenu("Start Eating")]
    public void StartEating()
    {
        if (!Application.isPlaying || stats == null || stats.isDead) return;
        stopWandering();
        targetTransform = Vector3.zero;
        bState = BehaviorState.Hungry;
    }

    [ContextMenu("Stop Eating")]
    public void StopEating()
    {
        if (bState == BehaviorState.Hungry) bState = BehaviorState.Default;
    }

    [ContextMenu("Die")]
    public void Die()
    {
        if (Application.isPlaying && stats != null) stats.isDead = true;
    }

    void Start()
    {
        mState = MovementState.Idle;
        bState = BehaviorState.Default;
        nState = NavigationState.Default;

        stats = gameObject.GetComponent<animalStats>();

        myTransform = transform;
        myCollider = gameObject.GetComponent<Collider>();
        wanderRadius = 8f;

        //base Walk Speed = 2f
        //base Run Speed = 8f
        moveSpeed = 2f;
        radiusOfSatisfaction = .5f;
        currentDirection = myTransform.forward;
    }

    void Update()
    {
        if (stats.isDead || deathStarted)
        {
            if (!deathStarted)
            {
                deathStarted = true;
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

        bool eating = bState == BehaviorState.Hungry && targetTransform == Vector3.zero;
        animator.SetBool("IsEating", eating);
        if (eating)
        {
            stopWandering();
            rb.linearVelocity = Vector3.zero;
            mState = MovementState.Idle;
            animator.SetInteger("MoveState", 0);
            return;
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

        if (stats.lookingForMate)
        {
            MateDetection();
        }

        if (bState == BehaviorState.Default && canWander)
        {
            bState = BehaviorState.Wandering;
            wanderingCoroutine = StartCoroutine(Wandering());
        }

        if (bState != BehaviorState.Default)
        {
            RunKinematicArrive();
        }

        if (mState == MovementState.Running)
        {
            animator.SetInteger("MoveState", 2);
            moveSpeed = 8f;
            rotationSpeed = 180f;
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
        Debug.Log("Wandering Start");

        float waitTime = Random.Range(3f, 10f);

        yield return new WaitForSeconds(waitTime);

        Debug.Log("Waited for Seconds: " + waitTime);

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

    private IEnumerator EnemyDetection()
    {
        int enemyCount = Physics.OverlapSphereNonAlloc(transform.position, enemyDetectionRadius, enemies, enemyLayer);

        if (enemyCount > 0)
        {
            stopWandering();
            bState = BehaviorState.Afraid;
            mState = MovementState.Running;

            Vector3 fleeDirection = Vector3.zero;

            for (int i = 0; i < enemyCount; i++)
            {
                Collider enemy = enemies[i];

                Vector3 difference = transform.position - enemy.transform.position;
                fleeDirection += difference;
            }

            if (fleeDirection != Vector3.zero)
            {
                fleeDirection.Normalize();
                targetTransform = transform.position + fleeDirection * enemyDetectionRadius;
            }
        }
        else
        {
            if (bState == BehaviorState.Afraid)
            {
                yield return new WaitForSeconds(2);
                //bState = BehaviorState.Default;
            }
        }
    }

    private void MateDetection()
    {
        Debug.Log("Detecting Mates");

        if (stats.lookingForMate && bState != BehaviorState.Afraid && bState != BehaviorState.Hungry)
        {
            List<Collider> suitors = new List<Collider> { };
             
            int deerCount = Physics.OverlapSphereNonAlloc(transform.position, mateDetectionRadius, deer, deerLayer);

            Debug.Log("Deer count: " + deerCount);

            if (deerCount > 1)
            {
                for (int i = 0; i < deerCount;i++)
                {
                    Collider suitor = deer[i];

                    animalStats sStats = suitor.GetComponentInParent<animalStats>();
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
                        animalStats sStats = suitor.GetComponentInParent<animalStats>();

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
                            Debug.Log("not isMating");
                            mState = MovementState.Walking;
                            targetTransform = mostAttractive.transform.position;

                            Debug.Log((myTransform.position - mostAttractive.transform.position).sqrMagnitude);

                            if ((myTransform.position - mostAttractive.transform.position).sqrMagnitude <= 2.3f)
                            {
                                Debug.Log("isMating");
                                isMating = true;
                                stats.currentMate = mostAttractive.GetComponentInParent<animalStats>();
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

        if(bState == BehaviorState.Mating)
        {
            obstacleLayer &= ~(1 << LayerMask.NameToLayer("Deer"));
        }
        else
        {
            obstacleLayer |= (1 << LayerMask.NameToLayer("Deer"));
        }

        // Cast the three rays
        forwardHit = Physics.Raycast(rayOrigin, forwardDirection, out forwardHitInfo, rayDistance, obstacleLayer);
        leftHit = Physics.Raycast(rayOrigin, leftDirection, out leftHitInfo, rayDistance, obstacleLayer);
        rightHit = Physics.Raycast(rayOrigin, rightDirection, out rightHitInfo, rayDistance, obstacleLayer);

        // Display the rays in the Scene view
        Debug.DrawRay(rayOrigin, forwardDirection * rayDistance, forwardHit ? Color.red : Color.green);
        Debug.DrawRay(rayOrigin, leftDirection * rayDistance, leftHit ? Color.red : Color.green);
        Debug.DrawRay(rayOrigin, rightDirection * rayDistance, rightHit ? Color.red : Color.green);

    }

    private void CalculateAvoidance()
    {
        if (nState == NavigationState.Default)
        {
            // No obstacle directly ahead means no avoidance is necessary
            if (!forwardHit && !leftHit && !rightHit)
            {
                noDetect = true;
                return;
            }

            // Determine available space on each side
            float leftClearance = leftHit ? leftHitInfo.distance : rayDistance;
            float rightClearance = rightHit ? rightHitInfo.distance : rayDistance;

            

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

            if (!leftHit && !rightHit)
            {
                if (noDetect)
                {
                    randomDirection = Random.value < 0.5f ? -1 : 1;
                    noDetect = false;
                }

                AlterDirection(randomDirection);

                return;
            }

            return;
        }
        
    }

    private void AlterDirection(int e)
    {
        Vector3 directionToTarget = targetTransform - myTransform.position;
        float originalDistance = directionToTarget.magnitude;

        Vector3 rotatedDirection = Quaternion.Euler(0f, turnSharpness * e, 0f) * directionToTarget;

        rotatedDirection = rotatedDirection.normalized * (originalDistance + 0);

        targetTransform = myTransform.position + rotatedDirection;
    }
}


