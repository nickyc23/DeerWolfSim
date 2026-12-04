using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class WolfBehavior : MonoBehaviour
{
    private float moveSpeed;
    private float radiusOfSatisfaction;

    private float wanderRadius;

    public Transform myTransform;
    public Vector3 targetTransform = Vector3.zero;

    [SerializeField] private Rigidbody rb;
    private Vector3 avoidanceDirection = Vector3.zero;

    [SerializeField] private Animator animator;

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
        moveSpeed = 3f;
        radiusOfSatisfaction = .5f;
    }

    void Update()
    {
        rb.angularVelocity = Vector3.zero;

        if (bState == BehaviorState.Default)
        {
            bState = BehaviorState.Wandering;
            StartCoroutine(Wandering());
        }


        if (bState != BehaviorState.Default)
        {
            RunKinematicArrive();
        }

        if (mState == MovementState.Walking)
        {
            animator.SetInteger("MoveState", 1);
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
        towardsTarget.y = 0f;

        // Check to see if the character is close enough to the target
        if (towardsTarget.magnitude < radiusOfSatisfaction)
        {
            // Close enough to stop
            rb.linearVelocity = Vector3.zero;
            targetTransform = Vector3.zero;
            mState = MovementState.Idle;
            bState = BehaviorState.Default;
            return;
        }

        // Normalize vector so we only use the direction
        towardsTarget.Normalize();

        // Combine target movement with obstacle avoidance
        Vector3 moveDirection = towardsTarget + avoidanceDirection * 2f;

        moveDirection.Normalize();

        // Face the target
        Quaternion targetRotation = Quaternion.LookRotation(moveDirection);

        // original turn speed = .1f
        myTransform.rotation = Quaternion.Lerp(myTransform.rotation, targetRotation, 0.01f);


        // Move along our forward vector (the direction we're facing)
        mState = MovementState.Walking;
        rb.linearVelocity = moveDirection *= moveSpeed;


        //Vector3 newPosition = myTransform.position;
        //newPosition += myTransform.forward * moveSpeed * Time.deltaTime;

        //myTransform.position = newPosition;

    }

    private IEnumerator Wandering()
    {
        //Debug.Log("Wandering Start");

        float waitTime = Random.Range(3f, 10f);

        yield return new WaitForSeconds(waitTime);

        //Debug.Log("Waited for Seconds: " + waitTime);

        Vector2 randomOffset = Random.insideUnitCircle.normalized * wanderRadius;

        targetTransform = new Vector3(myTransform.position.x + randomOffset.x, myTransform.position.y, myTransform.position.z + randomOffset.y);
    }
}


