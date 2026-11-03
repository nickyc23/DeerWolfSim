using UnityEngine;

public class gameController : MonoBehaviour
{
    public float gameSpeed = 1.0f;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
public enum MovementState
{
    Idle,
    Walking,
    Running
}

public enum BehaviorState
{
    Default,
    Wandering,
    Hungry,
    Afraid
}