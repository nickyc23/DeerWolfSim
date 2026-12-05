using UnityEngine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private Camera camera;

    private gameController gameController;
    private Vector3 selectedPosition;

    private float minZoom = -4f;
    private float maxZoom = -230f;

    private float zoomSpeed = 100f;
    private float zoomSmoothness = 8f;

    private float targetZoom;
    private float currentZoom;

    private float rotationSpeed = 5f;
    private float rotationSmoothness = 10f;

    private float targetX = 20f;
    private float targetY = 45f;

    private float currentX = 20f;
    private float currentY = 45f;

    private float movementSpeed = 50f;
    private float movementSmoothness = 8f;

    private Vector3 targetPosition;
    private float pivotHeight;

    private float resetSpeed = 6f;
    private float resetThreshold = 0.01f;

    private bool isResetting = false;

    private Vector3 resetTargetPosition;
    private Quaternion resetTargetRotation;

    public bool onSelect = false;
    public bool doneSelect = true;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        gameController = FindAnyObjectByType<gameController>();

        if (camera.orthographic)
        {
            minZoom *= -1;
            maxZoom *= -1;
        }

        targetZoom = maxZoom;
        currentZoom = maxZoom;

        targetPosition = transform.position;
        pivotHeight = transform.position.y;
    }

    // Update is called once per frame
    void Update()
    {
        if (gameController.creatureSelected)
        {
            selectedPosition = gameController.selectedCreature.transform.position;
            selectedPosition.y = pivotHeight;

            if (!onSelect)
            {
                onSelect = true;
                doneSelect = false;
            }

            if (!doneSelect)
            {
                HandleZoom();
                HandleMovement();
                HandleRotation();
            }
            else
            {
                maxZoom = -130f;

                HandleZoom();
                HandleMovement();
                HandleRotation();
            }
        }
        else
        {
            onSelect = false;
            doneSelect = true;
            maxZoom = -230f;

            HandleZoom();

            if (isResetting)
            {
                HandleCornerReset();
                return;
            }

            HandleRotation();
            HandleMovement();
        }
    }

    void HandleZoom()
    {
        float scroll = isResetting ? 0f : Input.GetAxis("Mouse ScrollWheel");

        float previousZoom = targetZoom;

        if (!doneSelect)
        {
            targetZoom = -10;

            currentZoom = Mathf.Lerp(
                currentZoom,
                targetZoom,
                Time.deltaTime * zoomSmoothness
            );

            camera.transform.localPosition = new Vector3(0, 0, currentZoom);

            doneSelect = currentZoom >= targetZoom - .1;
        }
        else
        {
            // Update desired zoom distance
            if (camera.orthographic)
            {
                targetZoom -= scroll * zoomSpeed;
            }
            else
            {
                targetZoom += scroll * zoomSpeed;
            }

            // Clamp desired distance
            if (camera.orthographic)
            {
                targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
            }
            else
            {
                targetZoom = Mathf.Clamp(targetZoom, maxZoom, minZoom);
            }

            // Smoothly approach desired distance
            currentZoom = Mathf.Lerp(
                currentZoom,
                targetZoom,
                Time.deltaTime * zoomSmoothness
            );

            // Apply zoom
            if (camera.orthographic)
            {
                camera.orthographicSize = currentZoom;
            }
            else
            {
                camera.transform.localPosition = new Vector3(0, 0, currentZoom);
            }

            if (!onSelect)
            {
                // Check whether we've reached maximum zoom-out
                bool reachedMaximum = camera.orthographic
                    ? targetZoom >= maxZoom
                    : targetZoom <= maxZoom;

                bool wasNotAtMaximum = camera.orthographic
                    ? previousZoom < maxZoom
                    : previousZoom > maxZoom;

                if (!isResetting && scroll < 0 && reachedMaximum && wasNotAtMaximum)
                {
                    StartCornerReset();
                }
            }
        }
    }

    void HandleRotation()
    {
        if (Input.GetMouseButton(1))
        {
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");

            targetY += mouseX * rotationSpeed;
            targetX -= mouseY * rotationSpeed;

            targetX = Mathf.Clamp(targetX, 2f, 90f);
        }

        currentX = Mathf.Lerp(
            currentX,
            targetX,
            Time.deltaTime * rotationSmoothness
        );

        currentY = Mathf.LerpAngle(
            currentY,
            targetY,
            Time.deltaTime * rotationSmoothness
        );

        transform.rotation = Quaternion.Euler(currentX, currentY, 0f);
    }

    void HandleMovement()
    {
        if (gameController.creatureSelected)
        {
            targetPosition = selectedPosition;
        }
        else
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            // Get camera-relative directions, ignoring vertical angle
            Vector3 forward = transform.forward;
            Vector3 right = transform.right;

            forward.y = 0;
            right.y = 0;

            forward.Normalize();
            right.Normalize();

            // Calculate movement direction
            Vector3 movement = (forward * vertical + right * horizontal).normalized;

            // Update target position
            targetPosition += movement * movementSpeed * Time.deltaTime;

            // Clamp X and Z coordinates
            targetPosition.x = Mathf.Clamp(targetPosition.x, -80f, 80f);
            targetPosition.z = Mathf.Clamp(targetPosition.z, -80f, 80f);

            // Preserve original height
            targetPosition.y = pivotHeight;
        }
        

        // Smoothly move toward target
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            Time.deltaTime * movementSmoothness
        );
    }

    void StartCornerReset()
    {
        float currentY = transform.eulerAngles.y;

        float[] cornerRotations = { 45f, 135f, 225f, 315f };

        float closestDistance = Mathf.Infinity;
        float closestRotation = 45f;

        foreach (float cornerRotation in cornerRotations)
        {
            float distance = Mathf.Abs(
                Mathf.DeltaAngle(currentY, cornerRotation)
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestRotation = cornerRotation;
            }
        }

        resetTargetPosition = new Vector3(0, transform.position.y, 0);

        resetTargetRotation = Quaternion.Euler(20f, closestRotation, 0f);

        isResetting = true;
    }

    void HandleCornerReset()
    {
        transform.position = Vector3.Lerp(
            transform.position,
            resetTargetPosition,
            Time.deltaTime * resetSpeed
        );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            resetTargetRotation,
            Time.deltaTime * resetSpeed
        );

        bool positionReached =
            Vector3.Distance(transform.position, resetTargetPosition) < resetThreshold;

        bool rotationReached =
            Quaternion.Angle(transform.rotation, resetTargetRotation) < 0.01f;

        if (positionReached && rotationReached)
        {
            transform.position = resetTargetPosition;
            transform.rotation = resetTargetRotation;

            // Synchronize movement and rotation targets
            targetPosition = resetTargetPosition;

            targetX = 20f;
            targetY = resetTargetRotation.eulerAngles.y;

            currentX = targetX;
            currentY = targetY;

            isResetting = false;
        }
    }
}
