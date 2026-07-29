using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using UnityEngine.UI;

public sealed class WhiteMemoryGame : MonoBehaviour
{
    private const int FaceCount = 100;
    private const int StartFaceCount = 12;
    private const int FaceCountStep = 7;
    private const int GoalFinds = 10;
    private const int WinPoints = 5;
    private const float RoundDuration = 6.5f;
    private const float ThinStartDelay = 1.5f;
    private const float ThinInterval = 0.35f;
    private const float NextRoundDelay = 0.85f;
    private const float CutInDuration = 0.85f;
    private const float CpuOpeningMinTime = 5.2f;
    private const float CpuOpeningMaxTime = 6.8f;
    private const float CpuFastMinTime = 2.6f;
    private const float CpuFastMaxTime = 4.2f;
    private const int MinimumVisibleDecoys = 4;
    private const int MaxRoundScore = 320;
    private const int MinRoundScore = 70;
    private const int WrongPenalty = 35;
    private const float TransitionSpeed = 5.5f;
    private const float TopGameplayMargin = 138f;
    private const float BottomGameplayMargin = 78f;
    private const float SideGameplayMargin = 16f;

    private readonly List<FaceView> faces = new();
    private readonly List<PulseRing> pulseRings = new();
    private readonly List<int> visibleDecoyIndices = new();
    private readonly List<Image> pressurePips = new();
    private readonly List<WhiteFace> whites = new()
    {
        new("Snow", new Color32(248, 251, 255, 255)),
        new("Milk", new Color32(255, 253, 245, 255)),
        new("Pearl", new Color32(242, 238, 228, 255)),
        new("Rice", new Color32(255, 250, 234, 255)),
        new("Porcelain", new Color32(239, 246, 247, 255)),
        new("Cloud", new Color32(235, 239, 242, 255)),
        new("Ivory", new Color32(255, 247, 218, 255)),
        new("Silk", new Color32(248, 243, 238, 255)),
        new("Chalk", new Color32(246, 246, 238, 255)),
        new("Paper", new Color32(252, 251, 244, 255)),
        new("Moon", new Color32(238, 240, 232, 255)),
        new("Sugar", new Color32(255, 252, 250, 255)),
    };

    [System.NonSerialized] private Camera gameplayCamera;
    [System.NonSerialized] private Mesh unitCircleMesh;
    [System.NonSerialized] private Material faceOutlineMaterial;
    [System.NonSerialized] private Material faceShadowMaterial;
    [System.NonSerialized] private Material faceFeatureMaterial;
    [System.NonSerialized] private Material pulseMaterial;
    [System.NonSerialized] private AudioSource audioSource;
    [System.NonSerialized] private AudioClip correctClip;
    [System.NonSerialized] private AudioClip wrongClip;
    [System.NonSerialized] private RectTransform faceLayer;
    [System.NonSerialized] private MeshCircleGraphic targetSwatch;
    [System.NonSerialized] private Text targetNameText;
    [System.NonSerialized] private Text scoreText;
    [System.NonSerialized] private Text progressText;
    [System.NonSerialized] private Text pressureText;
    [System.NonSerialized] private Text messageText;
    [System.NonSerialized] private Text resultText;
    [System.NonSerialized] private Text cutInText;
    [System.NonSerialized] private Button restartButton;
    [System.NonSerialized] private Image transitionOverlay;
    [System.NonSerialized] private Text transitionTitleText;
    [System.NonSerialized] private Text transitionBodyText;
    private int score;
    private int playerPoints;
    private int cpuPoints;
    private int combo;
    private int mistakes;
    private int foundCount;
    private int bestScore;
    private int activeFaceCount;
    private int targetIndex;
    private bool gameOver;
    private bool hasActiveRound;
    private bool playerLockedOut;
    private bool roundResolving;
    private float roundElapsed;
    private float thinTimer;
    private float nextRoundTimer;
    private float cpuClaimTime;
    private float cutInTimer;
    private float transitionAlpha;
    private float messageTimer;
    private float playerAverageClaimTime;
    private int lastPointerClickFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        if (FindAnyObjectByType<WhiteMemoryGame>() != null)
        {
            return;
        }

        var root = new GameObject("Find The White Game");
        DontDestroyOnLoad(root);
        root.AddComponent<WhiteMemoryGame>();
    }

    private void Start()
    {
        Application.runInBackground = true;
#if !UNITY_WEBGL
        Screen.SetResolution(1280, 720, false);
#endif
        QualitySettings.antiAliasing = 8;
        SetupWorldRendering();
        bestScore = PlayerPrefs.GetInt("FindThatWhiteBestScore", 0);
        BuildUi();
        StartGame();
    }

    private void Update()
    {
        if (gameOver)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                StartGame();
            }
#endif
            AnimateTransition(true);
            return;
        }

        AnimateTransition(false);

        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            if (messageTimer <= 0f)
            {
                messageText.text = roundResolving
                    ? "Next card..."
                    : playerLockedOut
                    ? "OTE-TSUKI. CPU can still take this card."
                    : "Take the target color before CPU does.";
            }
        }

        TickRoundTimer();
        HandleWorldClick();
        UpdateCutIn();
        UpdatePulseRings();
        MoveFaces();
    }

    private void BuildUi()
    {
        EnsureEventSystem();

        var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);

        var canvasComponent = canvas.GetComponent<Canvas>();
        canvasComponent.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasComponent.pixelPerfect = true;

        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        scaler.dynamicPixelsPerUnit = 2f;

        var background = CreatePanel(canvas.transform, "Background", new Color32(0, 0, 0, 0));
        Stretch(background.rectTransform);
        background.raycastTarget = false;

        var frame = CreatePanel(background.transform, "Frame", new Color32(0, 0, 0, 0));
        Stretch(frame.rectTransform);
        frame.raycastTarget = false;

        var inputCatcher = CreatePanel(frame.transform, "InputCatcher", new Color32(0, 0, 0, 0));
        Stretch(inputCatcher.rectTransform);
        inputCatcher.raycastTarget = true;
        var pointerRelay = inputCatcher.gameObject.AddComponent<PointerClickRelay>();
        pointerRelay.Owner = this;

        var header = CreatePanel(frame.transform, "Header", new Color32(38, 43, 55, 255));
        SetAnchors(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        header.rectTransform.pivot = new Vector2(0.5f, 1f);
        header.rectTransform.sizeDelta = new Vector2(0, 104);
        header.rectTransform.anchoredPosition = Vector2.zero;

        var title = CreateText(header.transform, "Title", "COLOR KARUTA", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        SetAnchors(title.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f));
        title.rectTransform.offsetMin = new Vector2(10, 48);
        title.rectTransform.offsetMax = new Vector2(202, -8);

        var rule = CreateText(header.transform, "Rule", "Beat CPU to 5 cards", 12, new Color32(210, 216, 226, 255), TextAnchor.MiddleLeft, FontStyle.Normal);
        SetAnchors(rule.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f));
        rule.rectTransform.offsetMin = new Vector2(12, 16);
        rule.rectTransform.offsetMax = new Vector2(204, -58);

        var wanted = CreatePanel(header.transform, "WantedPanel", new Color32(68, 74, 90, 255));
        SetAnchors(wanted.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        wanted.rectTransform.sizeDelta = new Vector2(214, 70);
        wanted.rectTransform.anchoredPosition = new Vector2(12, 0);

        targetSwatch = CreateCircleGraphic(wanted.transform, "TargetSwatch", Color.white);
        SetAnchors(targetSwatch.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
        targetSwatch.rectTransform.pivot = new Vector2(0f, 0.5f);
        targetSwatch.rectTransform.sizeDelta = new Vector2(58, 58);
        targetSwatch.rectTransform.anchoredPosition = new Vector2(9, 0);
        targetSwatch.ShowFace = false;

        targetNameText = CreateText(wanted.transform, "TargetName", "", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        SetAnchors(targetNameText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
        targetNameText.rectTransform.offsetMin = new Vector2(78, 7);
        targetNameText.rectTransform.offsetMax = new Vector2(-8, -7);

        var hudRight = CreatePanel(header.transform, "HudRight", new Color32(50, 55, 67, 255));
        SetAnchors(hudRight.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
        hudRight.rectTransform.pivot = new Vector2(1f, 0.5f);
        hudRight.rectTransform.sizeDelta = new Vector2(160, 66);
        hudRight.rectTransform.anchoredPosition = new Vector2(-16, 0);

        scoreText = CreateText(hudRight.transform, "Score", "", 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        SetAnchors(scoreText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f));
        scoreText.rectTransform.offsetMin = new Vector2(10, -5);
        scoreText.rectTransform.offsetMax = new Vector2(-10, -5);

        progressText = CreateText(hudRight.transform, "Progress", "", 13, new Color32(210, 216, 226, 255), TextAnchor.MiddleLeft, FontStyle.Normal);
        SetAnchors(progressText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f));
        progressText.rectTransform.offsetMin = new Vector2(10, 8);
        progressText.rectTransform.offsetMax = new Vector2(-10, 4);

        var pressurePanel = CreatePanel(frame.transform, "Pressure", new Color32(221, 217, 205, 255));
        SetAnchors(pressurePanel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        pressurePanel.rectTransform.pivot = new Vector2(0.5f, 1f);
        pressurePanel.rectTransform.sizeDelta = new Vector2(0, 34);
        pressurePanel.rectTransform.anchoredPosition = new Vector2(0, -104);

        pressureText = CreateText(pressurePanel.transform, "PressureLabel", "FULL CROWD", 14, new Color32(48, 53, 64, 255), TextAnchor.MiddleLeft, FontStyle.Bold);
        SetAnchors(pressureText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f));
        pressureText.rectTransform.offsetMin = new Vector2(10, 0);
        pressureText.rectTransform.offsetMax = new Vector2(430, 0);

        for (int i = 0; i < 20; i++)
        {
            var pip = CreatePanel(pressurePanel.transform, $"PressurePip {i + 1}", new Color32(235, 173, 78, 255));
            SetAnchors(pip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            pip.rectTransform.pivot = new Vector2(0f, 0.5f);
            pip.rectTransform.sizeDelta = new Vector2(12, 18);
            float x = 442 + i * 18;
            pip.rectTransform.anchoredPosition = new Vector2(x, 0);
            pressurePips.Add(pip);
        }

        var faceLayerObject = new GameObject("FaceLayer", typeof(RectTransform));
        faceLayerObject.transform.SetParent(frame.transform, false);
        faceLayer = faceLayerObject.GetComponent<RectTransform>();
        Stretch(faceLayer);

        for (int i = 0; i < FaceCount; i++)
        {
            faces.Add(CreateFace(i));
        }

        var bottomPanel = CreatePanel(frame.transform, "BottomPanel", new Color32(236, 233, 222, 255));
        SetAnchors(bottomPanel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f));
        bottomPanel.rectTransform.pivot = new Vector2(0.5f, 0f);
        bottomPanel.rectTransform.sizeDelta = new Vector2(0, 72);
        bottomPanel.rectTransform.anchoredPosition = Vector2.zero;

        resultText = CreateText(frame.transform, "Result", "", 30, new Color32(35, 39, 49, 255), TextAnchor.MiddleCenter, FontStyle.Bold);
        SetBottomStretch(resultText.rectTransform, 28, 38, 16);

        messageText = CreateText(frame.transform, "Message", "", 18, new Color32(139, 80, 52, 255), TextAnchor.MiddleCenter, FontStyle.Bold);
        SetBottomStretch(messageText.rectTransform, 14, 30, 16);

        cutInText = CreateText(frame.transform, "CutIn", "", 44, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetAnchors(cutInText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
        cutInText.rectTransform.sizeDelta = new Vector2(0, 72);
        cutInText.rectTransform.anchoredPosition = new Vector2(0, 8);
        cutInText.gameObject.SetActive(false);

        restartButton = CreateButton(frame.transform, "RestartButton", "RETRY", new Color32(54, 107, 128, 255));
        SetBottomCenter(restartButton.GetComponent<RectTransform>(), 0, 20, 150, 42);
        restartButton.onClick.AddListener(StartGame);

        transitionOverlay = CreatePanel(frame.transform, "TransitionOverlay", new Color32(20, 23, 30, 0));
        Stretch(transitionOverlay.rectTransform);
        transitionOverlay.raycastTarget = false;

        transitionTitleText = CreateText(transitionOverlay.transform, "TransitionTitle", "", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetAnchors(transitionTitleText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
        transitionTitleText.rectTransform.sizeDelta = new Vector2(0, 56);
        transitionTitleText.rectTransform.anchoredPosition = new Vector2(0, 34);

        transitionBodyText = CreateText(transitionOverlay.transform, "TransitionBody", "", 20, new Color32(222, 226, 234, 255), TextAnchor.MiddleCenter, FontStyle.Bold);
        SetAnchors(transitionBodyText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
        transitionBodyText.rectTransform.sizeDelta = new Vector2(0, 36);
        transitionBodyText.rectTransform.anchoredPosition = new Vector2(0, -18);
        SetTransitionAlpha(0f);
    }

    private void SetupWorldRendering()
    {
        gameplayCamera = Camera.main;
        if (gameplayCamera == null)
        {
            var cameraObject = new GameObject("Main Camera", typeof(Camera));
            gameplayCamera = cameraObject.GetComponent<Camera>();
            cameraObject.tag = "MainCamera";
        }

        gameplayCamera.transform.position = new Vector3(0f, 0f, -10f);
        gameplayCamera.transform.rotation = Quaternion.identity;
        gameplayCamera.orthographic = true;
        gameplayCamera.orthographicSize = 5.4f;
        gameplayCamera.clearFlags = CameraClearFlags.SolidColor;
        gameplayCamera.backgroundColor = new Color32(43, 47, 58, 255);
        gameplayCamera.allowMSAA = true;

        unitCircleMesh = CreateUnitCircleMesh(128);
        faceOutlineMaterial = CreateUnlitMaterial(new Color32(9, 11, 16, 255));
        faceShadowMaterial = CreateUnlitMaterial(new Color32(0, 0, 0, 90));
        faceFeatureMaterial = CreateUnlitMaterial(new Color32(52, 54, 60, 210));
        pulseMaterial = CreateUnlitMaterial(new Color32(255, 242, 168, 210));
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        correctClip = CreateToneClip("CorrectClick", 740f, 0.09f, 0.18f);
        wrongClip = CreateToneClip("WrongClick", 150f, 0.14f, 0.16f);
    }

    private void StartGame()
    {
        score = 0;
        playerPoints = 0;
        cpuPoints = 0;
        combo = 0;
        mistakes = 0;
        foundCount = 0;
        gameOver = false;
        hasActiveRound = false;
        playerLockedOut = false;
        roundResolving = false;
        nextRoundTimer = 0f;
        cpuClaimTime = 0f;
        cutInTimer = 0f;
        transitionAlpha = 0f;
        resultText.text = "";
        messageText.text = "Take the target color before CPU does.";
        cutInText.gameObject.SetActive(false);
        messageTimer = 0f;
        playerAverageClaimTime = 4.8f;
        lastPointerClickFrame = -1;
        restartButton.gameObject.SetActive(false);
        SetTransitionAlpha(0f);

        Canvas.ForceUpdateCanvases();
        SetFacesClickable(true);
        PickNewTarget();
        UpdateHud();
    }

    private void LayoutRoundFaces()
    {
        Rect bounds = GetGameplayBounds();
        for (int i = 0; i < activeFaceCount; i++)
        {
            float radius = Random.Range(28f, 40f);
            Vector2 position = FindOpenPosition(bounds, radius, i);
            var velocity = Random.insideUnitCircle.normalized * Random.Range(42f, 98f);
            if (velocity.sqrMagnitude < 1f)
            {
                velocity = Vector2.right * 62f;
            }

            faces[i].Reset(position, velocity, radius);
        }

        for (int i = activeFaceCount; i < faces.Count; i++)
        {
            faces[i].SetVisible(false);
        }
    }

    private Vector2 FindOpenPosition(Rect bounds, float radius, int placedCount)
    {
        const int Attempts = 90;
        const float Gap = 1.12f;
        float minX = bounds.xMin + radius;
        float maxX = bounds.xMax - radius;
        float minY = bounds.yMin + radius;
        float maxY = bounds.yMax - radius;

        if (minX > maxX || minY > maxY)
        {
            return bounds.center;
        }

        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            var candidate = new Vector2(Random.Range(minX, maxX), Random.Range(minY, maxY));
            bool overlaps = false;
            for (int i = 0; i < placedCount; i++)
            {
                float required = (radius + faces[i].Radius) * Gap;
                if (Vector2.SqrMagnitude(candidate - faces[i].Position) < required * required)
                {
                    overlaps = true;
                    break;
                }
            }

            if (!overlaps)
            {
                return candidate;
            }
        }

        return new Vector2(Random.Range(minX, maxX), Random.Range(minY, maxY));
    }

    private void PickNewTarget()
    {
        activeFaceCount = GetRoundFaceCount();
        LayoutRoundFaces();
        targetIndex = Random.Range(0, activeFaceCount);
        int targetWhite = Random.Range(0, whites.Count);
        var target = whites[targetWhite];
        visibleDecoyIndices.Clear();
        roundElapsed = 0f;
        thinTimer = 0f;
        hasActiveRound = true;
        playerLockedOut = false;
        roundResolving = false;
        nextRoundTimer = 0f;
        cpuClaimTime = CalculateCpuClaimTime();

        for (int i = 0; i < faces.Count; i++)
        {
            if (i >= activeFaceCount)
            {
                faces[i].SetVisible(false);
                continue;
            }

            if (i == targetIndex)
            {
                faces[i].SetWhite(target, true);
                faces[i].SetVisible(true);
                continue;
            }

            int whiteIndex = Random.Range(0, whites.Count);
            if (whiteIndex == targetWhite)
            {
                whiteIndex = (whiteIndex + Random.Range(1, whites.Count)) % whites.Count;
            }

            faces[i].SetWhite(whites[whiteIndex], false);
            faces[i].SetVisible(true);
            visibleDecoyIndices.Add(i);
        }

        targetSwatch.FillColor = target.Color;
        targetNameText.text = target.Name.ToUpperInvariant();
        UpdateHud();
    }

    private int GetRoundFaceCount()
    {
        return Mathf.Min(FaceCount, StartFaceCount + (playerPoints + cpuPoints) * FaceCountStep);
    }

    private float CalculateCpuClaimTime()
    {
        float totalCards = playerPoints + cpuPoints;
        float progression = Mathf.Clamp01(totalCards / (WinPoints * 2f - 2f));
        float learning = Mathf.Clamp01(foundCount * 0.16f + combo * 0.1f - mistakes * 0.18f);
        float playerPace = Mathf.InverseLerp(5.8f, 2.2f, playerAverageClaimTime);
        float challenge = Mathf.Clamp01(Mathf.Max(progression * 0.35f, learning * 0.65f + playerPace * 0.35f));

        float minTime = Mathf.Lerp(CpuOpeningMinTime, CpuFastMinTime, challenge);
        float maxTime = Mathf.Lerp(CpuOpeningMaxTime, CpuFastMaxTime, challenge);

        int cpuLead = cpuPoints - playerPoints;
        if (cpuLead > 0)
        {
            minTime += cpuLead * 0.65f;
            maxTime += cpuLead * 0.9f;
        }

        int playerLead = playerPoints - cpuPoints;
        if (playerLead > 1)
        {
            minTime -= (playerLead - 1) * 0.25f;
            maxTime -= (playerLead - 1) * 0.35f;
        }

        if (foundCount == 0)
        {
            minTime = Mathf.Max(minTime, CpuOpeningMinTime);
            maxTime = Mathf.Max(maxTime, CpuOpeningMaxTime - 0.2f);
        }

        minTime = Mathf.Clamp(minTime, 2.3f, 7.2f);
        maxTime = Mathf.Clamp(maxTime, minTime + 0.35f, 7.8f);
        return Random.Range(minTime, maxTime);
    }

    private void TickRoundTimer()
    {
        if (!hasActiveRound)
        {
            return;
        }

        roundElapsed += Time.deltaTime;

        if (roundResolving)
        {
            nextRoundTimer -= Time.deltaTime;
            if (nextRoundTimer <= 0f)
            {
                PickNewTarget();
            }

            UpdateHud();
            return;
        }

        if (roundElapsed >= cpuClaimTime)
        {
            ResolveCpuClaim();
            UpdateHud();
            return;
        }

        if (roundElapsed <= ThinStartDelay)
        {
            UpdateHud();
            return;
        }

        thinTimer += Time.deltaTime;
        while (thinTimer >= ThinInterval && visibleDecoyIndices.Count > MinimumVisibleDecoys)
        {
            thinTimer -= ThinInterval;
            int listIndex = Random.Range(0, visibleDecoyIndices.Count);
            int faceIndex = visibleDecoyIndices[listIndex];
            visibleDecoyIndices.RemoveAt(listIndex);
            faces[faceIndex].Vanish();
        }

        UpdateHud();
    }

    private void ResolveCpuClaim()
    {
        cpuPoints++;
        combo = 0;
        messageText.text = playerLockedOut ? "CPU took it after your fault." : "CPU TOOK IT!";
        messageTimer = 0.75f;
        ShowCutIn("CPU PAW!", new Color32(255, 208, 98, 255));
        PlaySound(wrongClip, 0.55f);
        SpawnSuccessPulse(faces[targetIndex].Position, faces[targetIndex].Radius);
        faces[targetIndex].RevealTarget();

        if (cpuPoints >= WinPoints)
        {
            EndGame(false);
            return;
        }

        ScheduleNextRound();
    }

    private void ScheduleNextRound()
    {
        roundResolving = true;
        playerLockedOut = true;
        nextRoundTimer = NextRoundDelay;
    }

    private void OnFaceClicked(int index)
    {
        if (gameOver || roundResolving)
        {
            return;
        }

        if (playerLockedOut)
        {
            messageText.text = "Already faulted. Wait for CPU.";
            messageTimer = 0.45f;
            return;
        }

        if (index == targetIndex)
        {
            playerAverageClaimTime = Mathf.Lerp(playerAverageClaimTime, roundElapsed, foundCount == 0 ? 0.45f : 0.25f);
            float speedRate = Mathf.Clamp01(1f - (roundElapsed / RoundDuration));
            int gain = Mathf.RoundToInt(Mathf.Lerp(MinRoundScore, MaxRoundScore, speedRate)) + combo * 35;
            score += gain;
            playerPoints++;
            combo++;
            foundCount++;
            messageText.text = $"PLAYER CARD! +{gain}";
            messageTimer = 0.7f;
            ShowCutIn("PLAYER PAW!", new Color32(130, 234, 160, 255));
            PlaySound(correctClip, 0.9f);
            SpawnSuccessPulse(faces[index].Position, faces[index].Radius);
            faces[index].PopCorrect();

            if (playerPoints >= WinPoints)
            {
                EndGame(true);
                return;
            }

            ScheduleNextRound();
        }
        else
        {
            mistakes++;
            combo = 0;
            score = Mathf.Max(0, score - WrongPenalty);
            playerLockedOut = true;
            cpuClaimTime = Mathf.Min(cpuClaimTime, roundElapsed + 1.6f);
            messageText.text = $"OTE-TSUKI! -{WrongPenalty}";
            messageTimer = 0.8f;
            ShowCutIn("OTE-TSUKI!", new Color32(238, 104, 96, 255));
            PlaySound(wrongClip, 0.75f);
            faces[index].FlashWrong();
        }

        UpdateHud();
    }

    private void HandleWorldClick()
    {
        bool clicked = false;
        Vector2 screenPosition = default;

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            clicked = true;
            screenPosition = Mouse.current.position.ReadValue();
        }
#else
        if (Input.GetMouseButtonDown(0))
        {
            clicked = true;
            screenPosition = Input.mousePosition;
        }
#endif

        if (clicked)
        {
            HandlePointerClick(screenPosition);
        }
    }

    private void HandlePointerClick(Vector2 screenPosition)
    {
        if (lastPointerClickFrame == Time.frameCount)
        {
            return;
        }

        lastPointerClickFrame = Time.frameCount;

        if (screenPosition.y < BottomGameplayMargin || screenPosition.y > Screen.height - TopGameplayMargin)
        {
            return;
        }

        int clickedIndex = -1;
        float closestDistance = float.MaxValue;
        for (int i = 0; i < activeFaceCount; i++)
        {
            if (!faces[i].IsVisible || !faces[i].Contains(screenPosition))
            {
                continue;
            }

            float distance = faces[i].DistanceTo(screenPosition);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                clickedIndex = i;
            }
        }

        if (clickedIndex >= 0)
        {
            OnFaceClicked(clickedIndex);
        }
    }

    private void MoveFaces()
    {
        Rect bounds = GetGameplayBounds();
        for (int i = 0; i < faces.Count; i++)
        {
            faces[i].Move(Time.deltaTime, bounds);
        }
    }

    private void EndGame(bool cleared)
    {
        gameOver = true;
        hasActiveRound = false;
        restartButton.gameObject.SetActive(true);
        SetFacesClickable(false);

        if (cleared)
        {
            bestScore = Mathf.Max(bestScore, score);
            PlayerPrefs.SetInt("FindThatWhiteBestScore", bestScore);
        }
        else
        {
            faces[targetIndex].RevealTarget();
        }

        resultText.text = "";
        messageText.text = "";
        cutInText.gameObject.SetActive(false);
        transitionTitleText.text = cleared ? "KARUTA WIN" : "CPU GOT 5";
        transitionBodyText.text = cleared
            ? $"Score {score}  /  Best {bestScore}"
            : $"Player {playerPoints}  /  CPU {cpuPoints}. Press Space to retry.";
        transitionOverlay.transform.SetAsLastSibling();
        restartButton.transform.SetAsLastSibling();
        UpdateHud();
    }

    private void UpdateHud()
    {
        if (scoreText == null || progressText == null || pressureText == null)
        {
            return;
        }

        scoreText.text = $"P {playerPoints} - {cpuPoints} CPU";
        progressText.text = $"FIRST TO {WinPoints}   COMBO {combo}\nMISS {mistakes}   BEST {bestScore}";

        int visibleCount = visibleDecoyIndices.Count + (hasActiveRound ? 1 : 0);
        int currentRoundScore = Mathf.RoundToInt(Mathf.Lerp(MinRoundScore, MaxRoundScore, Mathf.Clamp01(1f - (roundElapsed / RoundDuration))));
        if (hasActiveRound)
        {
            float cpuLeft = Mathf.Max(0f, cpuClaimTime - roundElapsed);
            pressureText.text = roundResolving
                ? "NEXT CARD"
                : playerLockedOut
                    ? $"OTE-TSUKI  CPU IN {cpuLeft:0.0}s"
                    : $"LEFT {visibleCount:00}/{activeFaceCount:00}  CPU {cpuLeft:0.0}s  +{currentRoundScore}";
        }
        else
        {
            pressureText.text = "READY";
        }

        float pressure = hasActiveRound ? Mathf.Clamp01(1f - (roundElapsed / RoundDuration)) : 1f;
        int litPips = Mathf.CeilToInt(pressure * pressurePips.Count);
        for (int i = 0; i < pressurePips.Count; i++)
        {
            pressurePips[i].color = i < litPips
                ? new Color32(235, 173, 78, 255)
                : new Color32(126, 121, 112, 255);
        }
    }

    private void ShowCutIn(string text, Color32 color)
    {
        if (cutInText == null)
        {
            return;
        }

        cutInText.text = text;
        cutInText.color = color;
        cutInText.transform.SetAsLastSibling();
        cutInText.gameObject.SetActive(true);
        cutInTimer = CutInDuration;
    }

    private void UpdateCutIn()
    {
        if (cutInTimer <= 0f || cutInText == null)
        {
            return;
        }

        cutInTimer -= Time.deltaTime;
        float alpha = Mathf.Clamp01(cutInTimer / CutInDuration);
        var color = cutInText.color;
        color.a = alpha;
        cutInText.color = color;
        cutInText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.1f, 1f, alpha);

        if (cutInTimer <= 0f)
        {
            cutInText.gameObject.SetActive(false);
        }
    }

    private void SetFacesClickable(bool clickable)
    {
        foreach (var face in faces)
        {
            face.SetClickable(clickable);
        }
    }

    private void AnimateTransition(bool show)
    {
        float targetAlpha = show ? 0.88f : 0f;
        transitionAlpha = Mathf.MoveTowards(transitionAlpha, targetAlpha, Time.deltaTime * TransitionSpeed);
        SetTransitionAlpha(transitionAlpha);
    }

    private void SetTransitionAlpha(float alpha)
    {
        if (transitionOverlay == null)
        {
            return;
        }

        bool visible = alpha > 0.01f;
        transitionOverlay.gameObject.SetActive(visible);

        var overlayColor = transitionOverlay.color;
        overlayColor.a = alpha;
        transitionOverlay.color = overlayColor;

        SetTextAlpha(transitionTitleText, alpha);
        SetTextAlpha(transitionBodyText, alpha);
    }

    private FaceView CreateFace(int index)
    {
        var root = new GameObject($"Face {index + 1}", typeof(RectTransform), typeof(CanvasRenderer), typeof(MeshCircleGraphic));
        root.transform.SetParent(faceLayer, false);
        var rect = root.GetComponent<RectTransform>();
        SetAnchors(rect, Vector2.zero, Vector2.zero);
        rect.pivot = new Vector2(0.5f, 0.5f);
        var graphic = root.GetComponent<MeshCircleGraphic>();
        graphic.raycastTarget = false;
        return new FaceView(rect, graphic);
    }

    private static Transform CreateMeshPart(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, float localScale)
    {
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = Vector3.one * localScale;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }

    private static MeshCircleGraphic CreateCircleGraphic(Transform parent, string name, Color32 color)
    {
        var circleObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(MeshCircleGraphic));
        circleObject.transform.SetParent(parent, false);
        var graphic = circleObject.GetComponent<MeshCircleGraphic>();
        graphic.FillColor = color;
        return graphic;
    }

    private Rect GetGameplayBounds()
    {
        return Rect.MinMaxRect(
            SideGameplayMargin,
            BottomGameplayMargin,
            Screen.width - SideGameplayMargin,
            Screen.height - TopGameplayMargin);
    }

    private float GetPixelToWorld()
    {
        return gameplayCamera.orthographicSize * 2f / Mathf.Max(1, Screen.height);
    }

    private static Mesh CreateUnitCircleMesh(int segments)
    {
        var vertices = new Vector3[segments + 1];
        var triangles = new int[segments * 3];
        vertices[0] = Vector3.zero;

        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        for (int i = 0; i < segments; i++)
        {
            int offset = i * 3;
            triangles[offset] = 0;
            triangles[offset + 1] = i == segments - 1 ? 1 : i + 2;
            triangles[offset + 2] = i + 1;
        }

        var mesh = new Mesh
        {
            name = "Unit Circle Mesh"
        };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material CreateUnlitMaterial(Color32 color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Unlit/Color");
        }

        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        var material = new Material(shader);
        SetMaterialColor(material, color);
        return material;
    }

    private static Material CloneMaterial(Material source, Color32 color)
    {
        var material = new Material(source);
        SetMaterialColor(material, color);
        return material;
    }

    private static void SetMaterialColor(Material material, Color32 color)
    {
        ConfigureSolidColorMaterial(material, color);
        material.color = color;
        if (material.HasProperty("_MainTex"))
        {
            material.SetTexture("_MainTex", Texture2D.whiteTexture);
        }

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }
    }

    private static void ConfigureSolidColorMaterial(Material material, Color32 color)
    {
        bool isTransparent = color.a < 255;
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", isTransparent ? 1f : 0f);
        }

        if (material.HasProperty("_Blend"))
        {
            material.SetFloat("_Blend", 0f);
        }

        if (material.HasProperty("_Cull"))
        {
            material.SetInt("_Cull", (int)CullMode.Off);
        }

        if (material.HasProperty("_SrcBlend"))
        {
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        }

        if (material.HasProperty("_DstBlend"))
        {
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        }

        if (material.HasProperty("_ZWrite"))
        {
            material.SetInt("_ZWrite", isTransparent ? 0 : 1);
        }

        material.renderQueue = isTransparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
        if (isTransparent)
        {
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        else
        {
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
    }

    private void SpawnSuccessPulse(Vector2 position, float radius)
    {
        float cameraDistance = -gameplayCamera.transform.position.z;
        Vector3 worldPosition = gameplayCamera.ScreenToWorldPoint(new Vector3(position.x, position.y, cameraDistance));
        float worldRadius = radius * GetPixelToWorld();
        var ringObject = new GameObject("Success Pulse", typeof(LineRenderer));
        ringObject.transform.SetParent(transform, false);
        ringObject.transform.position = worldPosition;

        var line = ringObject.GetComponent<LineRenderer>();
        line.loop = true;
        line.useWorldSpace = false;
        line.positionCount = 96;
        line.material = pulseMaterial;
        line.startWidth = worldRadius * 0.08f;
        line.endWidth = worldRadius * 0.08f;
        line.numCapVertices = 4;
        line.numCornerVertices = 4;

        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = Mathf.PI * 2f * i / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * worldRadius);
        }

        pulseRings.Add(new PulseRing(ringObject, line, worldRadius));
    }

    private void UpdatePulseRings()
    {
        for (int i = pulseRings.Count - 1; i >= 0; i--)
        {
            if (pulseRings[i].Update(Time.deltaTime))
            {
                Destroy(pulseRings[i].GameObject);
                pulseRings.RemoveAt(i);
            }
        }
    }

    private void PlaySound(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
    }

    private static AudioClip CreateToneClip(string name, float frequency, float duration, float volume)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        var samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Clamp01(1f - (t / duration));
            float wobble = Mathf.Sin(t * frequency * Mathf.PI * 2f);
            samples[i] = wobble * envelope * volume;
        }

        var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static Button CreateButton(Transform parent, string name, string label, Color32 color)
    {
        var buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        var image = buttonObject.GetComponent<Image>();
        image.color = color;

        var button = buttonObject.GetComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = Tint(color, 1.1f);
        colors.pressedColor = Tint(color, 0.86f);
        colors.selectedColor = Tint(color, 1.04f);
        button.colors = colors;

        var text = CreateText(buttonObject.transform, "Label", label, 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(text.rectTransform);
        text.raycastTarget = false;

        return button;
    }

    private static Image CreatePanel(Transform parent, string name, Color32 color)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        var image = panel.GetComponent<Image>();
        image.sprite = null;
        image.color = color;
        return image;
    }

    private static Text CreateText(Transform parent, string name, string text, int size, Color color, TextAnchor anchor, FontStyle style)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        var label = textObject.GetComponent<Text>();
        label.text = text;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color;
        label.alignment = anchor;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        eventSystem.AddComponent<InputSystemUIInputModule>();
#else
        eventSystem.AddComponent<StandaloneInputModule>();
#endif
    }

    private sealed class PointerClickRelay : MonoBehaviour, IPointerDownHandler
    {
        public WhiteMemoryGame Owner { private get; set; }

        public void OnPointerDown(PointerEventData eventData)
        {
            Owner?.HandlePointerClick(eventData.position);
        }
    }

    private static Color32 Tint(Color32 color, float multiplier)
    {
        return new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(color.r * multiplier), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(color.g * multiplier), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(color.b * multiplier), 0, 255),
            color.a);
    }

    private static void SetTextAlpha(Text text, float alpha)
    {
        if (text == null)
        {
            return;
        }

        var color = text.color;
        color.a = alpha;
        text.color = color;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
    }

    private static void SetBottomCenter(RectTransform rect, float x, float bottom, float width, float height)
    {
        SetAnchors(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, bottom);
    }

    private static void SetBottomStretch(RectTransform rect, float bottom, float height, float sidePadding)
    {
        SetAnchors(rect, new Vector2(0f, 0f), new Vector2(1f, 0f));
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(sidePadding, bottom);
        rect.offsetMax = new Vector2(-sidePadding, bottom + height);
    }

    private readonly struct WhiteFace
    {
        public WhiteFace(string name, Color32 color)
        {
            Name = name;
            Color = color;
        }

        public string Name { get; }
        public Color32 Color { get; }
    }

    private sealed class PulseRing
    {
        private readonly LineRenderer line;
        private readonly float baseRadius;
        private readonly float duration;
        private float age;

        public PulseRing(GameObject gameObject, LineRenderer line, float baseRadius)
            : this(gameObject, line, baseRadius, 0f, 0.42f)
        {
        }

        private PulseRing(GameObject gameObject, LineRenderer line, float baseRadius, float age, float duration)
        {
            GameObject = gameObject;
            this.line = line;
            this.baseRadius = baseRadius;
            this.age = age;
            this.duration = duration;
        }

        public GameObject GameObject { get; }

        public bool Update(float deltaTime)
        {
            age += deltaTime;
            float t = Mathf.Clamp01(age / duration);
            float scale = Mathf.Lerp(1f, 1.9f, t);
            GameObject.transform.localScale = Vector3.one * scale;

            var color = new Color(1f, 0.92f, 0.34f, 1f - t);
            line.startColor = color;
            line.endColor = color;
            line.startWidth = baseRadius * Mathf.Lerp(0.1f, 0.03f, t);
            line.endWidth = line.startWidth;
            return age >= duration;
        }
    }

    private sealed class FaceView
    {
        private readonly RectTransform root;
        private readonly MeshCircleGraphic graphic;
        private Vector2 velocity;
        private float radius;
        private float flashTimer;
        private Color32 baseColor;
        private bool isVisible;

        public FaceView(RectTransform root, MeshCircleGraphic graphic)
        {
            this.root = root;
            this.graphic = graphic;
        }

        public bool IsVisible => isVisible;
        public Vector2 Position => root.anchoredPosition;
        public float Radius => radius;

        public float DistanceTo(Vector2 screenPosition)
        {
            return Vector2.Distance(root.anchoredPosition, screenPosition);
        }

        public bool Contains(Vector2 screenPosition)
        {
            return DistanceTo(screenPosition) <= radius;
        }

        public void Reset(Vector2 position, Vector2 newVelocity, float newRadius)
        {
            root.gameObject.SetActive(true);
            root.anchoredPosition = position;
            root.sizeDelta = Vector2.one * (newRadius * 2f);
            root.localScale = Vector3.one;
            velocity = newVelocity;
            radius = newRadius;
            flashTimer = 0f;
            isVisible = true;
        }

        public void SetWhite(WhiteFace white, bool isTarget)
        {
            baseColor = white.Color;
            graphic.FillColor = baseColor;
            if (isTarget)
            {
                root.SetAsLastSibling();
            }
        }

        public void SetVisible(bool visible)
        {
            root.gameObject.SetActive(visible);
            isVisible = visible;
        }

        public void Vanish()
        {
            SetVisible(false);
        }

        public void Move(float deltaTime, Rect bounds)
        {
            if (!isVisible)
            {
                return;
            }

            Vector2 position = root.anchoredPosition + velocity * deltaTime;
            if (position.x < bounds.xMin + radius || position.x > bounds.xMax - radius)
            {
                position.x = Mathf.Clamp(position.x, bounds.xMin + radius, bounds.xMax - radius);
                velocity.x *= -1f;
            }

            if (position.y < bounds.yMin + radius || position.y > bounds.yMax - radius)
            {
                position.y = Mathf.Clamp(position.y, bounds.yMin + radius, bounds.yMax - radius);
                velocity.y *= -1f;
            }

            root.anchoredPosition = position;

            if (flashTimer > 0f)
            {
                flashTimer -= deltaTime;
                if (flashTimer <= 0f)
                {
                    graphic.FillColor = baseColor;
                }
            }
        }

        public void PopCorrect()
        {
            graphic.FillColor = new Color32(130, 234, 160, 255);
            flashTimer = 0.2f;
        }

        public void FlashWrong()
        {
            graphic.FillColor = new Color32(238, 104, 96, 255);
            flashTimer = 0.35f;
        }

        public void RevealTarget()
        {
            graphic.FillColor = new Color32(255, 223, 96, 255);
            flashTimer = 0.45f;
        }

        public void SetClickable(bool clickable)
        {
            isVisible = clickable && root.gameObject.activeSelf;
        }
    }
}
