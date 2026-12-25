using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Performance")]
    [SerializeField, Range(30, 240)] private int frameRateLimit = 60;
    private int previousFrameRate;

    private void OnEnable()
    {
        if (Application.isBatchMode) return;
        previousFrameRate = Application.targetFrameRate;
        Application.targetFrameRate = frameRateLimit;
    }

    private void OnDisable()
    {
        if (!Application.isBatchMode)
            Application.targetFrameRate = previousFrameRate;
    }

    [Header("Movement")]
    [SerializeField] private float rotateSpeed = 75f;
    [SerializeField] private float walkSpeed = 7f;
    [SerializeField] private float runSpeed = 10f;
    [SerializeField] private float jumpForce = 6f;
    [SerializeField] private float gravity = -9.81f;

    [Header("Dash")]
    [SerializeField] private float dashSpeed = 27f;
    [SerializeField] private float dashDuration = 0.16f;
    [SerializeField] private float dashCooldown = 0.85f;
    private Vector3 dashDirection;
    private float dashLeft, dashDelay;
    private bool airJumpReady = true;

    [Header("Wall Run")]
    [SerializeField] private LayerMask wallLayer;
    [SerializeField] private float wallCheckDistance = 0.8f;
    [SerializeField] private float wallRunStartSpeed = 11f; 
    [SerializeField] private float wallDeceleration = 3.5f; 
    [SerializeField] private float minWallSpeed = 0.5f;     
    [SerializeField] private float cameraTiltAngle = 20f;
    [SerializeField] private float cameraTiltSpeed = 10f;

    [Header("Wall Jump")]
    [SerializeField] private float wallJumpUpForce = 7f;
    [SerializeField] private float wallJumpSideForce = 10f;

    private CharacterController characterController;
    public float FootHeight => transform.position.y + characterController.center.y - characterController.height*.5f;
    private Camera playerCamera;
    private Vector3 velocity;
    private Vector3 wallJumpVelocity;
    private Vector3 rotation;

    private bool isWallRunning;
    private float currentWallSpeed;
    private bool wallLeft;
    private bool wallRight;
    private RaycastHit leftWallHit;
    private RaycastHit rightWallHit;
    private float wallRunCooldown;

    private RunMenu menu;
    private void Awake()
    {
        if (GameObject.Find("B_Finish") != null) menu = gameObject.AddComponent<RunMenu>();
    }

    private Vector3 startPoint;
    private void Start()
    {
        startPoint = transform.position;
        characterController = GetComponent<CharacterController>();
        playerCamera = GetComponentInChildren<Camera>();
        if (!menu) Cursor.lockState = CursorLockMode.Locked;
    }

    private bool climbing;
    private const float JumpBuffer = 0.16f;
    private const float EdgeGrace = 0.12f;
    private float queuedJump, groundGrace, wallGrace;
    private Vector3 lastWallNormal;
    private bool spaceHeld;

    private void ClearJump()
    {
        queuedJump = groundGrace = wallGrace = 0f;
    }

    private void JumpOffWall()
    {
        ClearJump();
        StopWallRun(0.25f);
        velocity.y = wallJumpUpForce;
        wallJumpVelocity = lastWallNormal * wallJumpSideForce;
    }

    private bool CanClimb(Vector2 input)
    {
        Vector3 direction=Quaternion.Euler(0f,rotation.y,0f)*new Vector3(input.x,0f,input.y);
        Vector3 foot=transform.position+characterController.center
            -Vector3.up*(characterController.height*.5f-.08f);
        if(!Physics.Raycast(foot,direction,out var hit,characterController.radius+.45f,
                            wallLayer,QueryTriggerInteraction.Ignore)) return false;
        if(hit.collider.name=="B_Finish")
            return input.y>0f && hit.normal.z<-.9f && direction.z>.5f;
        return Mathf.Abs(hit.normal.y)<.1f && Vector3.Dot(direction,hit.normal)<-.4f
            && hit.collider.TryGetComponent<RoutePlatform>(out var platform) && platform.IsFrontWall;
    }
    void FixedUpdate()
    {
        if(menu && menu.Playing) RoutePlatform.Advance();
    }

    private void Respawn()
    {
        characterController.enabled = false;
        transform.position = startPoint;
        characterController.enabled = true;
        velocity = wallJumpVelocity = rotation = Vector3.zero;
        climbing = false;
        airJumpReady = true;
        dashLeft = dashDelay = 0f;
        ClearJump();
        StopWallRun(0f);
    }

    private void Update()
    {
        if (menu && !menu.Playing)
        {
            ClearJump();
            spaceHeld = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            return;
        }
        var keyboard = Keyboard.current;
        if ((menu ? FootHeight <= RoutePlatform.PlayerLimit : transform.position.y < -24f) || (!menu && keyboard != null && keyboard.rKey.wasPressedThisFrame))
        {
            Respawn();
        }
        var mouse = Mouse.current;
        if (keyboard == null) return;
        float dt = Time.deltaTime;
        queuedJump = Mathf.Max(0f, queuedJump - dt);
        groundGrace = Mathf.Max(0f, groundGrace - dt);
        wallGrace = Mathf.Max(0f, wallGrace - dt);
        var space = keyboard.spaceKey;
        if (space.wasPressedThisFrame || (space.isPressed && !spaceHeld))
            queuedJump = JumpBuffer;
        spaceHeld = space.isPressed;

        if (wallRunCooldown > 0)
            wallRunCooldown -= Time.deltaTime;

        Vector2 moveInput = Vector2.zero;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1;
        moveInput = moveInput.normalized;

        bool grounded = characterController.isGrounded;
        if (grounded && velocity.y <= 0f)
        {
            wallRunCooldown = 0f;
            airJumpReady = true;
            groundGrace = EdgeGrace;
            wallGrace = 0f;
        }

        if (!grounded && moveInput.y > 0f && wallRunCooldown <= 0f)
            CheckForWalls();
        else
            wallLeft = wallRight = false;

        bool climbNow = moveInput != Vector2.zero && CanClimb(moveInput);
        bool canWallRun = !climbNow && (wallLeft || wallRight);

        if (canWallRun)
        {
            if (!isWallRunning)
            {
                isWallRunning = true;
                float currentHorizontalSpeed = new Vector3(velocity.x, 0, velocity.z).magnitude;
                currentWallSpeed = Mathf.Max(currentHorizontalSpeed, wallRunStartSpeed);
            }

            currentWallSpeed = Mathf.MoveTowards(currentWallSpeed, 0f, wallDeceleration * Time.deltaTime);

            if (currentWallSpeed <= minWallSpeed)
            {
                StopWallRun(0.5f);
                HandleNormalMovement(keyboard, moveInput);
            }
            else
            {
                HandleWallRun();
            }
        }
        else
        {
            if (isWallRunning)
            {
                StopWallRun(0.2f);
            }
            HandleNormalMovement(keyboard, moveInput);
        }


        if (climbNow)
        {
            groundGrace = wallGrace = 0f;
            velocity.y = 10f;
            wallJumpVelocity = Vector3.zero;
        }
        else if (climbing)
        {
            if (queuedJump > 0f && moveInput != Vector2.zero)
            {
                velocity.y = jumpForce;
                ClearJump();
            }
            else velocity.y = moveInput != Vector2.zero ? 1.5f : 0f;
        }
        else if (!isWallRunning && queuedJump > 0f && airJumpReady && !grounded)
        {
            velocity.y = jumpForce;
            airJumpReady = false;
            ClearJump();
        }
        climbing = climbNow;
        if (mouse != null) HandleCamera(mouse);

        wallJumpVelocity = Vector3.Lerp(wallJumpVelocity, Vector3.zero, 8f * Time.deltaTime);
        Vector3 motion = (velocity + wallJumpVelocity) * Time.deltaTime;

        dashDelay = Mathf.Max(0f, dashDelay - dt);
        if (keyboard.eKey.wasPressedThisFrame && dashDelay <= 0f)
        {
            Vector3 local = moveInput == Vector2.zero ? Vector3.forward : new Vector3(moveInput.x, 0f, moveInput.y);
            dashDirection = Quaternion.Euler(0f, rotation.y, 0f) * local;
            dashLeft = dashDuration;
            dashDelay = dashCooldown;
        }
        if (dashLeft > 0f)
        {
            float step = Mathf.Min(dt, dashLeft);
            motion.x += (dashDirection.x * dashSpeed - velocity.x - wallJumpVelocity.x) * step;
            motion.z += (dashDirection.z * dashSpeed - velocity.z - wallJumpVelocity.z) * step;
            dashLeft -= step;
        }

        Vector3 before = transform.position;
        characterController.Move(motion);
        if (menu && menu.Playing && RoutePlatform.HitLaser(characterController, before))
        {
            Respawn();
            if (playerCamera) playerCamera.transform.localRotation = Quaternion.identity;
        }
    }

    private void StopWallRun(float cooldown)
    {
        isWallRunning = false;
        currentWallSpeed = 0f;
        wallRunCooldown = cooldown;
    }

    private void CheckForWalls()
    {
        Vector3 right = Quaternion.Euler(0, rotation.y, 0) * Vector3.right;
        Vector3 origin = transform.position + characterController.center;
        float sphereRadius = characterController.radius * 0.8f;

        bool keepRight = isWallRunning && wallRight;
        bool keepLeft = isWallRunning && wallLeft;
        wallRight = Physics.SphereCast(origin, sphereRadius, right, out rightWallHit, wallCheckDistance, wallLayer);
        wallLeft = Physics.SphereCast(origin, sphereRadius, -right, out leftWallHit, wallCheckDistance, wallLayer);

        if (wallRight) wallRight = ResolveRouteFace(ref rightWallHit, right);
        if (wallLeft) wallLeft = ResolveRouteFace(ref leftWallHit, -right);

        if (wallRight && wallLeft)
        {
            wallRight = keepRight || (!keepLeft && rightWallHit.distance <= leftWallHit.distance);
            wallLeft = !wallRight;
        }
    }

    private static bool ResolveRouteFace(ref RaycastHit hit, Vector3 cast)
    {
        if (hit.collider.name == "B_Finish") return false;
        if (!hit.collider.TryGetComponent<RoutePlatform>(out var platform))
            return true;
        if (!platform.IsWall) return false;
        Vector3 axis = hit.transform.right;
        float side = Vector3.Dot(axis, cast);
        if (Mathf.Abs(side) < 0.5f) return false;
        hit.normal = side > 0f ? -axis : axis;
        return true;
    }

    private void OnDrawGizmos()
    {
        if (characterController == null) return;
        Vector3 right = Quaternion.Euler(0, rotation.y, 0) * Vector3.right;
        Vector3 origin = transform.position + characterController.center;

        Gizmos.color = wallRight ? Color.green : Color.red;
        Gizmos.DrawLine(origin, origin + right * wallCheckDistance);

        Gizmos.color = wallLeft ? Color.green : Color.red;
        Gizmos.DrawLine(origin, origin - right * wallCheckDistance);
    }


    private void HandleWallRun()
    {
        Vector3 wallNormal = wallRight ? rightWallHit.normal : leftWallHit.normal;

        Vector3 wallForward = Vector3.Cross(wallNormal, Vector3.up);
        Vector3 cameraForward = Quaternion.Euler(0, rotation.y, 0) * Vector3.forward;

        if ((cameraForward - wallForward).magnitude > (cameraForward - -wallForward).magnitude)
        {
            wallForward = -wallForward;
        }

        velocity.x = wallForward.x * currentWallSpeed;
        velocity.z = wallForward.z * currentWallSpeed;
        velocity.y = 0f;
        var surface = wallRight ? rightWallHit.collider : leftWallHit.collider;
        if (surface.TryGetComponent<RoutePlatform>(out var route) && route.IsWall)
        {
            float target = surface.bounds.max.y - 12.1f;
            velocity.y = Mathf.Clamp((target - transform.position.y) * 6f, 0f, 7f);
        }

        lastWallNormal = wallNormal;
        wallGrace = EdgeGrace;
        groundGrace = 0f;
        if (queuedJump > 0f) JumpOffWall();
    }

    private void HandleNormalMovement(Keyboard keyboard, Vector2 moveInput)
    {
        float speed = keyboard.leftShiftKey.isPressed ? runSpeed : walkSpeed;
        Vector3 move = Quaternion.Euler(0, rotation.y, 0) * new Vector3(moveInput.x, 0, moveInput.y);
        velocity.x = move.x * speed;
        velocity.z = move.z * speed;

        if (queuedJump > 0f && groundGrace > 0f)
        {
            velocity.y = jumpForce;
            ClearJump();
        }
        else if (queuedJump > 0f && wallGrace > 0f)
        {
            JumpOffWall();
        }
        else if (characterController.isGrounded && velocity.y <= 0f)
        {
            velocity.y = -5f;
        }
        else
        {
            velocity.y += gravity * Time.deltaTime;
        }
    }

    private void HandleCamera(Mouse mouse)
    {
        Vector2 mouseDelta = mouse.delta.ReadValue() * (rotateSpeed / 350f) * (menu ? menu.Sensitivity : 1f);
        rotation.y += mouseDelta.x;
        rotation.x = Mathf.Clamp(rotation.x - mouseDelta.y, -90f, 90f);

        float targetTilt = 0f;
        if (isWallRunning)
        {
            targetTilt = wallLeft ? -cameraTiltAngle : cameraTiltAngle;
        }

        rotation.z = Mathf.Lerp(rotation.z, targetTilt, cameraTiltSpeed * Time.deltaTime);
        playerCamera.transform.localEulerAngles = rotation;
    }
}






