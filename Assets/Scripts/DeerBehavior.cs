using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

public class DeerBehavior : MonoBehaviour
{
    private float moveSpeed;
    private float radiusOfSatisfaction;

    private Vector3 currentDirection;
    [SerializeField] private float rotationSpeed = 360f;
    [SerializeField] private float turnSpeed = 2f;

    private float wanderRadius;

    public Transform myTransform;
    public Vector3 targetTransform = Vector3.zero;

    [SerializeField] private Rigidbody rb;
    private Vector3 avoidanceDirection = Vector3.zero;

    [SerializeField] private Animator animator;

    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private float detectionRadius = 10f;
    private Collider[] enemies = new Collider[20];

    public MovementState mState;
    public BehaviorState bState;

    void Start()
    {
        mState = MovementState.Idle;
        bState = BehaviorState.Default;

        myTransform = transform;
        wanderRadius = 8f;

        //base Walk Speed = 2f
        //base Run Speed = 8f
        moveSpeed = 2f;
        radiusOfSatisfaction = .5f;
        currentDirection = myTransform.forward;
    }

    void Update()
    {
        rb.angularVelocity = Vector3.zero;

        StartCoroutine(EnemyDetection());

        if (bState == BehaviorState.Default)
        {
            bState = BehaviorState.Wandering;
            StartCoroutine(Wandering());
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
            rotationSpeed = 360f;
        }
        else
        {
            animator.SetInteger("MoveState", 0);
        }
    }

    private void OnCollisionStay(Collision collision)
    {

        if (collision.gameObject.tag != "Obstacle")
        {
            return;
        }
        else
        {

            // Calculate vector from player to obstacle
            Vector3 toObstacle = collision.gameObject.transform.position - myTransform.position;
            toObstacle.Normalize();
            toObstacle.y = 0f;

            //Debug.DrawRay(myTransform.position + Vector3.up, toObstacle, Color.yellow);
            //Debug.DrawRay(myTransform.position + Vector3.up, myTransform.right, Color.cyan);

            float dot = Vector3.Dot(myTransform.right, toObstacle);
            //print(dot);

            // Obstacle is on the left of the obstacle -> push player right
            if (dot < 0f)
            {
                avoidanceDirection = myTransform.right;
            }
            else
            {
                avoidanceDirection = -myTransform.right;
            }
        }

        //Debug.Break ();
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.tag == "Obstacle")
        {
            avoidanceDirection = Vector3.zero;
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

        // Check to see if the character is close enough to the target
        if (towardsTarget.magnitude < radiusOfSatisfaction)
        {
            // Close enough to stop
            rb.linearVelocity = Vector3.zero;
            targetTransform = Vector3.zero;
            mState = MovementState.Idle;
            bState = BehaviorState.Default;
            currentDirection = myTransform.forward;
            return;
        }

        // Normalize vector so we only use the direction
        towardsTarget.Normalize();

        // Combine target movement with obstacle avoidance
        Vector3 moveDirection = towardsTarget + avoidanceDirection * 2f;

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

        targetTransform = new Vector3(myTransform.position.x + randomOffset.x, 0f, myTransform.position.z + randomOffset.y);

        mState = MovementState.Walking;
    }

    private IEnumerator EnemyDetection()
    {
        int enemyCount = Physics.OverlapSphereNonAlloc(transform.position, detectionRadius, enemies, enemyLayer);

        if (enemyCount > 0)
        {
            StopCoroutine(Wandering());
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
                targetTransform = transform.position + fleeDirection * detectionRadius;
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
}


