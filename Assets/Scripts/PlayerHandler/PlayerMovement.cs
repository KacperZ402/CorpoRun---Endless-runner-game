using UnityEngine;
using System.Collections.Generic;

public class PlayerMovement : MonoBehaviour
{
    [Header("Ruch")]
    public float moveSpeedZ = 50f;
    [SerializeField] private float maxMoveSpeedZ = 100f;
    [SerializeField] private float speedStepDistanceZ = 1000f; // Co ile jednostek w osi Z gracz przyspiesza
    [SerializeField] private float speedIncreasePerStep = 5.0f;
    public float laneDistance = 3f;
    public float laneChangeSmoothTime = 0.08f;
    public float laneChangeMaxSpeed = 25f;
    [SerializeField] private float laneSpeedIncrease = 1.5f;
    private float speedMultiplier = 1f;
    private bool isBoosting;
    private float boostHeight;
    private bool gravityBeforeBoost = true;
    public bool IsBoosting => isBoosting;
    private float startMoveSpeedZ;
    private float nextSpeedMilestoneZ;
    private bool isMaxSpeedReached = false;
    private Vector3 lastPlatformPosition; // miejsce odrodzenia na ostatniej platformie
    private bool isHovering; // po boost'cie: bez grawitacji, dopóki pod graczem nie ma podłogi
    [SerializeField] private float hoverGroundCheckDistance = 10f;
    private int hoverGroundMask;

    [Header("Skalowanie Animacji Biegu")]
    [SerializeField] private float maxRunAnimMultiplier = 1.35f;


    [Header("Skok")]
    public float jumpForce = 8f;
    public float riseMultiplier = 2.5f;
    public float fallMultiplier = 3.5f;
    [Header("Lot między budynkami")]
    public float floatyRiseMultiplier = 1.1f; // Powolne wznoszenie
    public float floatyFallMultiplier = 1.5f; // Powolne opadanie
    public bool isBetweenBuildings { get; private set; }

    [Header("Minigra przed skokiem na następny budynek")]
    [Tooltip("Pasek z zielonym polem, który pokazuje się po wejściu w GlassTrigger na końcu budynku. Puste = bez minigry, gracz skacze sam.")]
    [SerializeField] private JumpMiniGame jumpMiniGamePrefab;
    [Tooltip("Jak wysoko wznosi się pewny skok, czyli ten po trafieniu w zielone pole")]
    [SerializeField] private float sureJumpHeight = 22f;

    private const float SureJumpTakeOff = 4f; // ile jednostek przed końcem podłogi gracz się wybija
    private const float SureJumpLanding = 8f; // ile jednostek za ścianą następnego budynku ląduje
    private const float ExitPillarsDepth = 6f; // słupki między szybami stoją tyle jednostek przed końcem podłogi

    private JumpMiniGame jumpMiniGame;
    private float edgeZ;         // koniec podłogi budynku, z którego gracz skacze
    private bool isSureJump;     // gracz trafił w zielone pole: gra sama wybije go z krawędzi i doprowadzi na następny budynek
    private bool isSureJumpInAir;
    private Vector3 sureJumpStart;
    private Vector3 sureJumpEnd;

    [Header("Detekcja Podłoża")]
    [SerializeField] private Transform groundCheck; // Punkt pod stopami gracza
    [SerializeField] private float groundDistance = 0.2f;
    [SerializeField] private float jumpBufferTime = 0.35f;


    private float jumpBufferCounter;

    [Header("Odrodzenie po Continue")]
    [Tooltip("Ile jednostek za początkiem platformy odradza się gracz. Mniej: postać chowa się za ścianą z drzwiami. Więcej: staje w pierwszym rzędzie przeszkód.")]
    [SerializeField] private float respawnOffsetZ = 18f;

    [Header("Dźwięk")]
    [Tooltip("Ile sekund w powietrzu, żeby lądowanie zagrało dźwięk (krótkie przerwy, np. między kafelkami podłogi, są pomijane)")]
    [SerializeField] private float minAirTimeForLandSound = 0.2f;
    private float airTime;

    [Header("Slide")]
    public float slideDuration = 0.5f;
    [Range(0.1f, 1f)] public float slideColliderYMultiplier = 0.45f;
    public float slideDownVelocity = 8f;
    [SerializeField] private float slideDownIncrease = 2.0f;

    [Header("Obrót przy zmianie pasa")]
    [SerializeField] private Transform visualRoot;            // model postaci (puste = obiekt z Animatorem)
    [SerializeField] private float laneTurnAngle = 30f;       // maks. skręt w stopniach
    [SerializeField] private float laneTurnSharpness = 15f;   // jak szybko model dochodzi do kąta

    private float currentTurnYaw;
    private Quaternion visualBaseRotation;

    private float lastZPosition;
    [Header("Detekcja Śmierci przez Uderzenie")]

    [Header("System Śmierci")]
    [SerializeField] private Collider mainCollider;
    private Collider[] groundColliders = new Collider[5]; // Pamięć na optymalny detektor podłoża

    [Header("Animator")]
    public bool useAnimator = true;
    public string jumpTriggerName = "Jump";
    public string slideTriggerName = "Slide";
    public string isGroundedBoolName = "IsGrounded";
    public string jumpStateTag = "Jump"; // Tag stanu animacji skoku w Animatorze
    public string isFallingBoolName = "IsFalling";
    public string jumpLockBoolName = "JumpLock";
    public string HeadCoverBoolName = "HeadCover";
    private string glassTriggerTag = "GlassTrigger";
    private string seqTriggerTag = "SegTrigger";
    private readonly int runSpeedMultHash = Animator.StringToHash("RunSpeedMultiplier");
    public bool followCameraY { get; private set; } = false;
    public float lockedFloorY { get; private set; }

    private Rigidbody rb;
    private Collider playerCollider;
    private CapsuleCollider capsuleCollider;
    private Animator animator;

    private int currentLane;
    private float laneVelocity;
    private bool slideRequested;
    public bool jumpAvailable;
    public bool isSliding;
    public bool isGrounded;

    private float currentSlideTimer = 0f;
    private float baseCapsuleHeight;
    private Vector3 baseCapsuleCenter;
    private int jumpTriggerHash;
    private int slideTriggerHash;
    private int turnLeftTriggerHash;
    private int turnRightTriggerHash;
    private int isGroundedBoolHash;
    private int isFallingBoolHash;
    private int jumpLockBoolHash;
    private int headCoverBoolHash;
    private bool jumpAnimationLock;

    private float targetX;
    private float nextX;
    private Transform currentPlatform; // platforma, której punkt odrodzenia jest już zapisany

    // Trwa minigra: dotknięcia zatrzymują wskaźnik, a nie sterują postacią
    public bool IsInputTaken => jumpMiniGame != null && jumpMiniGame.TakesInput;

    private bool CanControl => isActiveAndEnabled && !PauseAndNavigationMenu.IsGamePaused && !IsInputTaken;
    private bool CanJumpOrSlide => CanControl && !isBoosting && !isHovering && !isSureJump;

    public void MoveLeft() { if (CanControl) RequestLaneChange(-1); }
    public void MoveRight() { if (CanControl) RequestLaneChange(1); }
    public void Jump() { if (CanJumpOrSlide) jumpBufferCounter = jumpBufferTime; }
    public void Slide() { if (CanJumpOrSlide) slideRequested = true; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerCollider = GetComponent<Collider>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        animator = GetComponentInChildren<Animator>();

        if (rb != null)
            rb.constraints |= RigidbodyConstraints.FreezeRotation;

        if (capsuleCollider != null)
        {
            baseCapsuleHeight = capsuleCollider.height;
            baseCapsuleCenter = capsuleCollider.center;
        }

        if (visualRoot == null && animator != null)
            visualRoot = animator.transform;

        if (visualRoot != null)
            visualBaseRotation = visualRoot.localRotation;
        lockedFloorY = transform.position.y;
        currentLane = Mathf.Clamp(1, 0, 2);

        jumpTriggerHash = Animator.StringToHash(jumpTriggerName);
        slideTriggerHash = Animator.StringToHash(slideTriggerName);
        isGroundedBoolHash = Animator.StringToHash(isGroundedBoolName);
        isFallingBoolHash = Animator.StringToHash(isFallingBoolName);
        jumpLockBoolHash = Animator.StringToHash(jumpLockBoolName);
        headCoverBoolHash = Animator.StringToHash(HeadCoverBoolName);

        hoverGroundMask = ~LayerMask.GetMask("Player"); // promień nie łapie samego gracza

    }

    private void Start()
    {
        SetLanePositionImmediately(currentLane);
        UpdateAnimatorGroundedState();
        startMoveSpeedZ = moveSpeedZ;
        nextSpeedMilestoneZ = transform.position.z + speedStepDistanceZ;
        CreateJumpMiniGame();

        if (useAnimator && animator != null)
        {
            animator.SetFloat(runSpeedMultHash, 1f);
        }
    }

    private void Update()
    {
        if (PauseAndNavigationMenu.IsGamePaused) return;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) MoveRight();
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) MoveLeft();
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Jump();
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Slide();
    }

    private void FixedUpdate()
    {
        // Zbijanie bufora skoku
        if (jumpBufferCounter > 0)
        {
            jumpBufferCounter -= Time.fixedDeltaTime;
        }
        lastZPosition = rb.position.z;

        UpdateSpeedByDistance();
        //Debug.Log(moveSpeedZ);

        // Detekcja podłoża: kula w punkcie pod stopami gracza
        isGrounded = false;
            int hitCount = Physics.OverlapSphereNonAlloc(groundCheck.position, groundDistance, groundColliders);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = groundColliders[i];
                if (col != mainCollider && !col.isTrigger)
                {
                    isGrounded = true;
                    jumpAvailable = true;
                    
                    // Zapisuje platformę TYLKO gdy wejdziemy na NOWĄ. Liczy się cała platforma, a nie to,
                    // na czym stoi gracz, więc karton albo odłamki szkła nie przenoszą punktu odrodzenia
                    Transform platform = col.transform.root;
                    if (!isBetweenBuildings && platform != currentPlatform)
                    {
                        lastPlatformPosition = platform.position + Vector3.forward * respawnOffsetZ;
                        currentPlatform = platform; // Zapamiętuje tę platformę, żeby jej nie nadpisywać co klatkę
                    }
                    break;
                }
            }

        // dźwięk lądowania – tylko po prawdziwym locie
        if (isGrounded)
        {
            if (airTime >= minAirTimeForLandSound)
                AudioManager.Play(SoundType.Land);
            airTime = 0f;
        }
        else
        {
            airTime += Time.fixedDeltaTime;
        }

        Vector3 velocity = rb.linearVelocity;

        // Zmiana toru
        targetX = LaneToWorldX(currentLane);
        nextX = Mathf.SmoothDamp(rb.position.x, targetX, ref laneVelocity, laneChangeSmoothTime, laneChangeMaxSpeed, Time.fixedDeltaTime);
        velocity.x = (nextX - rb.position.x) / Time.fixedDeltaTime;
        velocity.z = moveSpeedZ * speedMultiplier;

        // Boost: bez grawitacji, skoków i slide'ów – trzymamy wysokość, żeby nie spaść między budynkami
        if (isBoosting || isHovering)
        {
            // zawis kończy się, gdy pod graczem pojawi się podłoga – wtedy wraca grawitacja i normalny ruch
            if (isHovering && Physics.Raycast(rb.position + Vector3.up * 0.1f, Vector3.down,
                    hoverGroundCheckDistance, hoverGroundMask, QueryTriggerInteraction.Ignore))
            {
                isHovering = false;
                rb.useGravity = gravityBeforeBoost;
            }
            else
            {
                velocity.y = Mathf.Clamp((boostHeight - rb.position.y) / Time.fixedDeltaTime, -10f, 10f);
                rb.linearVelocity = velocity;
                UpdateAnimatorGroundedState();
                return;
            }
        }

        // Pewny skok po trafieniu w minigrze
        if (isSureJump && FollowSureJump(ref velocity))
        {
            rb.linearVelocity = velocity;
            UpdateAnimatorGroundedState();
            return;
        }

        // Skok (na podstawie bufora)
        if (jumpBufferCounter > 0f && jumpAvailable)
        {
            velocity.y = jumpForce;
            TakeOff();
        }

        // Wślizg
        if (slideRequested)
        {
            StartSlide();
            velocity.y = -Mathf.Abs(slideDownVelocity);
        }
        slideRequested = false;

        // Aktualizujemy prędkość zanim nałożymy modyfikatory grawitacji i wślizgu
        rb.linearVelocity = velocity;

        // Modyfikatory grawitacji
        if (rb.linearVelocity.y <= 0f)
        {
            // Spadanie 
            rb.linearVelocity += (fallMultiplier - 1f) * Physics.gravity.y * Time.fixedDeltaTime * Vector3.up;
        }
        else
        {
            // Wznoszenie
            rb.linearVelocity += (riseMultiplier - 1f) * Physics.gravity.y * Time.fixedDeltaTime * Vector3.up;
        }

        // Czas trwania wślizgu
        if (isSliding)
        {
            currentSlideTimer -= Time.fixedDeltaTime;
            if (currentSlideTimer <= 0f)
            {
                EndSlide();
            }
        }

        UpdateAnimatorGroundedState();
    }
    private void LateUpdate()
    {
        if (visualRoot == null) return;

        // pełny skręt przez pierwszą połowę zmiany pasa, potem płynny powrót do prosta
        float offset = LaneToWorldX(currentLane) - transform.position.x;
        float halfLane = Mathf.Max(0.01f, laneDistance * 0.5f);
        float targetYaw = Mathf.Clamp(offset / halfLane, -1f, 1f) * laneTurnAngle;

        float t = 1f - Mathf.Exp(-laneTurnSharpness * Time.deltaTime);
        currentTurnYaw = Mathf.Lerp(currentTurnYaw, targetYaw, t);

        visualRoot.localRotation = Quaternion.Euler(0f, currentTurnYaw, 0f) * visualBaseRotation;
    }

    // Wybicie: wspólne dla zwykłego i pewnego skoku
    private void TakeOff()
    {
        EndSlide(); // Przerywamy wślizg jeśli był aktywny

        jumpBufferCounter = 0f; // Zużyto bufor
        jumpAvailable = false;  // Zużyto prawo do skoku
        isGrounded = false;
        jumpAnimationLock = true;
        AudioManager.Play(SoundType.Jump);

        if (useAnimator && animator != null)
            animator.SetTrigger(jumpTriggerHash);
    }

    private void CreateJumpMiniGame()
    {
        PauseAndNavigationMenu menu = FindAnyObjectByType<PauseAndNavigationMenu>(FindObjectsInactive.Include);
        if (jumpMiniGamePrefab == null || menu == null || menu.Hud == null) return;

        jumpMiniGame = Instantiate(jumpMiniGamePrefab, menu.Hud);
        jumpMiniGame.gameObject.SetActive(false);
    }

    private void StartJumpMiniGame(Transform platform)
    {
        Transform endOfFloor = platform.Find("endPoint");
        if (jumpMiniGame == null || endOfFloor == null) return;
        if (isBoosting || isHovering) return; // przeleci nad przerwą bez skoku

        edgeZ = endOfFloor.position.z;
        jumpMiniGame.Begin(this, edgeZ);
    }

    // Wołane przez JumpMiniGame, gdy gracz trafi w zielone pole
    public void StartSureJump()
    {
        isSureJump = true;
        isSureJumpInAir = false;
    }

    private void CancelSureJump()
    {
        isSureJump = false;
        if (jumpMiniGame != null) jumpMiniGame.Cancel();
    }

    // Prowadzi gracza od krawędzi po łuku na to samo piętro następnego budynku, przy każdej prędkości tak samo.
    // Zwraca false, gdy rządzi zwykły ruch: przed wybiciem i po dotarciu nad piętro
    private bool FollowSureJump(ref Vector3 velocity)
    {
        if (!isSureJumpInAir)
        {
            if (rb.position.z < edgeZ - SureJumpTakeOff) return false;

            isSureJumpInAir = true;
            sureJumpStart = rb.position;
            sureJumpEnd = FindLandingPoint();
            if (jumpAvailable) TakeOff(); // jeśli gracz skoczył wcześniej sam, to po prostu leci dalej
        }

        float t = Mathf.InverseLerp(sureJumpStart.z, sureJumpEnd.z, rb.position.z + velocity.z * Time.fixedDeltaTime);
        if (t >= 1f)
        {
            isSureJump = false;
            return false;
        }

        // im wyżej gracz jest na starcie, tym niższy łuk, żeby nie zahaczył głową o górę okna
        float arcHeight = Mathf.Max(0f, sureJumpHeight - (sureJumpStart.y - sureJumpEnd.y));
        float y = Mathf.Lerp(sureJumpStart.y, sureJumpEnd.y, t) + 4f * arcHeight * t * (1f - t);

        // silnik fizyki dołoży jeszcze grawitację, więc od razu ją odejmujemy
        velocity.y = (y - rb.position.y) / Time.fixedDeltaTime - Physics.gravity.y * Time.fixedDeltaTime;
        return true;
    }

    private Vector3 FindLandingPoint()
    {
        Vector3 end = new Vector3(0f, sureJumpStart.y, edgeZ + endPlaftormTrigger.BuildingGap + SureJumpLanding);

        // podłoga piętra pod miejscem lądowania
        if (Physics.Raycast(end + Vector3.up * 10f, Vector3.down, out RaycastHit floor, 30f, hoverGroundMask, QueryTriggerInteraction.Ignore))
            end.y = floor.point.y + 0.3f;

        return end;
    }

    private void UpdateSpeedByDistance()
    {
        if (isMaxSpeedReached) return;

        if (rb.position.z >= nextSpeedMilestoneZ)
        {
            nextSpeedMilestoneZ += speedStepDistanceZ;
            moveSpeedZ = Mathf.Min(moveSpeedZ + speedIncreasePerStep, maxMoveSpeedZ);

            // Szybsza zmiana pasa
            laneChangeMaxSpeed += laneSpeedIncrease;

            // Mocniejszy docisk do ziemi przy wślizgu
            slideDownVelocity += slideDownIncrease;

            // Tempo animacji biegu zmienia się tylko razem z prędkością
            if (useAnimator && animator != null)
            {
                // Obliczamy na jakim procencie między startową a maksymalną prędkością jesteśmy (0.0 -> 1.0)
                float t = (moveSpeedZ - startMoveSpeedZ) / (maxMoveSpeedZ - startMoveSpeedZ);

                // Mnożnik animacji nóg rośnie od 1.0 do maxRunAnimMultiplier

                float newAnimMult = Mathf.Lerp(1f, maxRunAnimMultiplier, t);
                animator.SetFloat(runSpeedMultHash, newAnimMult);
                Debug.Log(newAnimMult);
            }

            if (moveSpeedZ >= maxMoveSpeedZ)
            {
                isMaxSpeedReached = true;
            }
        }
    }

    private void StartSlide()
    {
        isSliding = true;
        currentSlideTimer = slideDuration; // Zaczynamy odliczanie
        AudioManager.Play(SoundType.Slide);

        if (useAnimator && animator != null)
            animator.SetTrigger(slideTriggerHash);

        // Błyskawiczna zmiana collidera
        if (capsuleCollider != null)
        {
            float newHeight = Mathf.Max(0.1f, baseCapsuleHeight * slideColliderYMultiplier);
            capsuleCollider.height = newHeight;

            Vector3 newCenter = baseCapsuleCenter;
            newCenter.y = baseCapsuleCenter.y * slideColliderYMultiplier;
            capsuleCollider.center = newCenter;
        }
    }

    public void EndSlide()
    {
        if (!isSliding) return; // Zapobiega podwójnemu resetowaniu

        isSliding = false;
        currentSlideTimer = 0f;

        // Błyskawiczny powrót collidera
        if (capsuleCollider != null)
        {
            capsuleCollider.height = baseCapsuleHeight;
            capsuleCollider.center = baseCapsuleCenter;
        }
    }

    private void RequestLaneChange(int direction)
    {
        int targetLane = Mathf.Clamp(currentLane + direction, 0, 2);
        if (targetLane == currentLane)
            return;
        if (isSureJump && !HasTimeToChangeLane())
            return;

        currentLane = targetLane;
    }

    // W pewnym skoku nie zmieniamy toru tuż przed ścianą, bo gracz trafiłby w słupek między szybami
    private bool HasTimeToChangeLane()
    {
        float pillarsZ = isSureJumpInAir ? edgeZ + endPlaftormTrigger.BuildingGap : edgeZ - ExitPillarsDepth;
        float seconds = laneDistance / laneChangeMaxSpeed + 3f * laneChangeSmoothTime;
        return rb.position.z + moveSpeedZ * seconds < pillarsZ - capsuleCollider.radius;
    }


    private void UpdateAnimatorGroundedState()
    {
        if (!useAnimator || animator == null)
            return;

        if (jumpAnimationLock)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            bool inJumpState = state.IsTag(jumpStateTag);

            if (inJumpState)
            {
                if (state.normalizedTime >= 0.98f && !animator.IsInTransition(0))
                    jumpAnimationLock = false;
            }
            else
            {
                jumpAnimationLock = false;
            }
        }

        bool grounded = isGrounded || isBoosting || isHovering;
        bool animatorGrounded = grounded || jumpAnimationLock;
        bool animatorFalling = !grounded && !jumpAnimationLock;

        animator.SetBool(isGroundedBoolHash, animatorGrounded);
        animator.SetBool(isFallingBoolHash, animatorFalling);
        animator.SetBool(jumpLockBoolHash, jumpAnimationLock);
    }

    public Vector3 RespawnPoint
    {
        get
        {
            Vector3 point = lastPlatformPosition;

            // w długim skoku gracz mógł jeszcze nie dotknąć nowej platformy, a poprzednia już zniknęła – wtedy liczy się ta pod nim
            if (currentPlatform == null && Physics.Raycast(rb.position + Vector3.up, Vector3.down, out RaycastHit hit,
                    50f, hoverGroundMask, QueryTriggerInteraction.Ignore))
                point = hit.transform.root.position + Vector3.forward * respawnOffsetZ;

            // najwyżej o długość gracza dalej niż miejsce śmierci, żeby nie przeskoczyć triggera, który stawia kolejne platformy
            float maxZ = rb.position.z + 2f * capsuleCollider.radius * transform.lossyScale.z;
            return new Vector3(LaneToWorldX(1), point.y, Mathf.Min(point.z, maxZ));
        }
    }

    // Wołane przez PlayerLife przy wskrzeszeniu (już po teleportacji gracza)
    public void ResetForRevive()
    {
        laneVelocity = 0f;
        currentLane = 1;
        currentTurnYaw = 0f; // śmierć przy zmianie pasa zostawia postać skręconą w bok
        EndSlide();
        jumpAvailable = false;
        isGrounded = false;
        jumpAnimationLock = false;
        jumpBufferCounter = 0f;

        riseMultiplier = 3.5f;
        fallMultiplier = 3f;
        isBetweenBuildings = false;
        followCameraY = false;
        lockedFloorY = transform.position.y;

        CancelSureJump();
        ResetBoostState();
    }

    // Wołane przez SpeedBoostPowerUp
    public void StartBoost(float multiplier)
    {
        speedMultiplier = Mathf.Max(1f, multiplier);
        if (isBoosting) return; // odświeżenie boosta

        // nowy boost w trakcie zawisu – grawitacja i wysokość są już ustawione
        if (!isHovering)
        {
            boostHeight = rb.position.y;
            gravityBeforeBoost = rb.useGravity;
            rb.useGravity = false;
        }

        isHovering = false;
        isBoosting = true;
        CancelSureJump(); // boost sam przeniesie gracza nad przerwą

        EndSlide();
        jumpBufferCounter = 0f;
        slideRequested = false;
    }

    public void EndBoost()
    {
        if (!isBoosting) return;

        isBoosting = false;
        speedMultiplier = 1f;

        // grawitacja wraca dopiero, gdy pod graczem będzie podłoga (patrz FixedUpdate)
        isHovering = true;
    }

    // Pełny reset boosta i zawisu (np. przy Revive)
    private void ResetBoostState()
    {
        if (!isBoosting && !isHovering) return;

        isBoosting = false;
        isHovering = false;
        speedMultiplier = 1f;
        rb.useGravity = gravityBeforeBoost;
    }

    private float LaneToWorldX(int lane)
    {
        return (lane - 1) * laneDistance;
    }

    private void SetLanePositionImmediately(int lane)
    {
        Vector3 pos = transform.position;
        pos.x = LaneToWorldX(lane);
        transform.position = pos;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(glassTriggerTag))
        {
            // Używamy boola zamiast triggera, żeby animacja trwała dopóki gracz jest w strefie
            if (animator != null)
                animator.SetBool(headCoverBoolHash, true);
            isBetweenBuildings = !isBetweenBuildings;
            if (isBetweenBuildings)
            {
                riseMultiplier = floatyRiseMultiplier;
                fallMultiplier = floatyFallMultiplier;
                StartJumpMiniGame(other.transform.parent);
            }
            else
            {
                riseMultiplier = 3.5f;
                fallMultiplier = 3f;
            }
            followCameraY = true;

        }
        if (other.CompareTag(seqTriggerTag))
        {
            // Zapisujemy pozycję samego Triggera jako punkt odrodzenia
            lastPlatformPosition = other.transform.position;
            currentPlatform = other.transform.root; // budynek ma wiele pięter – jego podłoga nie może już nadpisać tego punktu
            lockedFloorY = other.transform.position.y;
            followCameraY = false;
        }

    }
    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(glassTriggerTag))
        {
            // Gracz rozbił szybę i przez nią przeszedł – opuszczamy ręce
            if (animator != null)
                animator.SetBool(headCoverBoolHash, false);
        }
    }
    //private void OnDrawGizmosSelected()
    //{
    //    if (groundCheck != null)
    //    {
    //        Gizmos.color = Color.green;
    //        Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
    //    }
    //}
}