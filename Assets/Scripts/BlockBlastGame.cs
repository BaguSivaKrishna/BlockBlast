using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class BlockBlastGame : MonoBehaviour
{
    private static bool launchDirectlyIntoGame;
    private int boardSize;
    private const float BoardPixels = 930f;
    private const float BoardPadding = 12f;
    private const float BoardSpacing = 3f;

    private static readonly Vector2Int[][] Shapes =
    {
        new[] { P(0, 0) },
        new[] { P(0, 0), P(1, 0) },
        new[] { P(0, 0), P(1, 0), P(2, 0) },
        new[] { P(0, 0), P(0, 1), P(0, 2) },
        new[] { P(0, 0), P(1, 0), P(0, 1) },
        new[] { P(0, 0), P(1, 0), P(0, 1), P(1, 1) },
        new[] { P(0, 0), P(1, 0), P(2, 0), P(1, 1) },
        new[] { P(0, 0), P(0, 1), P(0, 2), P(1, 0) },
        new[] { P(0, 0), P(1, 0), P(2, 0), P(2, 1) },
        new[] { P(0, 0), P(1, 0), P(2, 0), P(3, 0) },
        new[] { P(0, 0), P(0, 1), P(0, 2), P(0, 3) },
        new[] { P(0, 0), P(1, 0), P(2, 0), P(0, 1), P(1, 1), P(2, 1) }
    };

    private bool[,] occupied;
    private Image[,] cells;
    private Image[,] cellHighlights;
    private Image[,] cellShadows;
    private Color[,] placedColors;
    private readonly List<DraggablePiece> trayPieces = new List<DraggablePiece>();

    private Color background;
    private Color panel;
    private Color emptyCell;
    private Color blockColor;
    private Color validPreview;
    private Color invalidPreview;
    private Color completionPreview;
    private Color clearHighlight;
    private Color accent;
    private Color textColor;

    private RectTransform boardRect;
    private RectTransform trayRect;
    private RectTransform canvasRect;
    private Text scoreText;
    private Text bestText;
    private GameObject overlay;
    private GameObject settingsScreen;
    private GameObject mainMenuContent;
    private GameObject settingsOptions;
    private GameObject resetDialog;
    private int selectedSize;
    private int selectedTheme;
    private bool soundEnabled;
    private Text selectionSummary;
    private int dealColorOffset;
    private int score;
    private int remainingPieces;
    private float cellSize;
    private bool isClearing;
    private AudioSource audioSource;
    private AudioClip clearSound;
    private AudioClip placeSound;
    private AudioClip denySound;
    private readonly List<Vector2Int> previewCells = new List<Vector2Int>();

    public Transform DragLayer => canvasRect;
    public float DragPieceScale => cellSize / DraggablePiece.PreviewCellSize;

    public void PlayDenySound()
    {
        if (soundEnabled)
            audioSource.PlayOneShot(denySound);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<BlockBlastGame>() == null)
            new GameObject("BlockBlastGame").AddComponent<BlockBlastGame>();
    }

    private void Awake()
    {
        bool showSettingsOnStart = !launchDirectlyIntoGame;
        launchDirectlyIntoGame = false;
        Application.targetFrameRate = 60;
        LoadSettings();
        EnsureCamera();
        SetupAudio();
        BuildUi();
        StartNewGame();
        if (showSettingsOnStart)
            ShowSettings();
        else
            settingsScreen.SetActive(false);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape))
            return;

        if (settingsScreen.activeSelf)
        {
            if (settingsOptions.activeSelf)
                ShowMainMenu();
            else
                Application.Quit();
        }
        else if (resetDialog.activeSelf)
            resetDialog.SetActive(false);
        else if (overlay.activeSelf)
            overlay.SetActive(false);
        else
            ShowSettings();
    }

    private void LoadSettings()
    {
        boardSize = PlayerPrefs.GetInt("GridSize", 10);
        selectedSize = boardSize;
        selectedTheme = PlayerPrefs.GetInt("Theme", 0);
        soundEnabled = PlayerPrefs.GetInt("SoundEnabled", 1) == 1;
        occupied = new bool[boardSize, boardSize];
        cells = new Image[boardSize, boardSize];
        cellHighlights = new Image[boardSize, boardSize];
        cellShadows = new Image[boardSize, boardSize];
        placedColors = new Color[boardSize, boardSize];
        ApplyTheme(selectedTheme);
    }

    private void ApplyTheme(int theme)
    {
        if (theme == 1)
        {
            background = Hex("#10231B"); panel = Hex("#17382B"); emptyCell = Hex("#28513D");
            blockColor = Hex("#66E39A"); accent = Hex("#FFD166"); textColor = Hex("#F1FFF7");
        }
        else if (theme == 2)
        {
            background = Hex("#25132D"); panel = Hex("#3D1F49"); emptyCell = Hex("#593066");
            blockColor = Hex("#DA79FF"); accent = Hex("#FFB55E"); textColor = Hex("#FFF4FF");
        }
        else
        {
            background = Hex("#10182B"); panel = Hex("#17233C"); emptyCell = Hex("#243451");
            blockColor = Hex("#55B6FF"); accent = Hex("#FFD45A"); textColor = Hex("#F4F7FF");
        }
        validPreview = Hex("#78E6A3");
        invalidPreview = Hex("#FF6B79");
        completionPreview = accent;
        clearHighlight = Hex("#FFF4A3");
    }

    public bool TryPlace(DraggablePiece piece, Vector2 screenPosition)
    {
        if (isClearing)
            return false;

        ClearPlacementPreview();
        if (!TryGetPlacement(piece.Shape, screenPosition, out int originX, out int originY))
            return false;
        if (!CanPlace(piece.Shape, originX, originY))
            return false;

        foreach (Vector2Int point in piece.Shape)
        {
            int x = originX + point.x;
            int y = originY + point.y;
            occupied[x, y] = true;
            placedColors[x, y] = piece.BlockColor;
            SetCellAppearance(x, y, piece.BlockColor, true);
        }

        score += piece.Shape.Length;
        if (soundEnabled)
            audioSource.PlayOneShot(placeSound);
        piece.MarkPlaced();
        remainingPieces--;
        UpdateScore();

        if (FindCompletedLines(out List<int> rows, out List<int> columns))
        {
            ShowFloatingPoints((rows.Count + columns.Count) * (rows.Count + columns.Count) * 10);
            StartCoroutine(AnimateAndClearLines(rows, columns));
        }
        else
            ContinueAfterPlacement();

        return true;
    }

    public void ShowPlacementPreview(Vector2Int[] shape, Vector2 screenPosition)
    {
        ClearPlacementPreview();
        if (!TryGetPlacement(shape, screenPosition, out int originX, out int originY))
            return;

        bool valid = CanPlace(shape, originX, originY);
        foreach (Vector2Int point in shape)
        {
            int x = originX + point.x;
            int y = originY + point.y;
            if (x < 0 || x >= boardSize || y < 0 || y >= boardSize)
                continue;

            SetCellAppearance(x, y, valid ? validPreview : invalidPreview, true);
            AddPreviewCell(x, y);
        }

        if (valid)
            HighlightLinesCompletedByPlacement(shape, originX, originY);
    }

    public void ClearPlacementPreview()
    {
        foreach (Vector2Int point in previewCells)
            SetCellAppearance(
                point.x,
                point.y,
                occupied[point.x, point.y] ? placedColors[point.x, point.y] : emptyCell,
                occupied[point.x, point.y]);
        previewCells.Clear();
    }

    private void HighlightLinesCompletedByPlacement(Vector2Int[] shape, int originX, int originY)
    {
        for (int y = 0; y < boardSize; y++)
        {
            bool full = true;
            for (int x = 0; x < boardSize; x++)
                full &= occupied[x, y] || ShapeContainsCell(shape, originX, originY, x, y);
            if (!full) continue;

            for (int x = 0; x < boardSize; x++)
            {
                SetCellAppearance(x, y, completionPreview, true);
                AddPreviewCell(x, y);
            }
        }

        for (int x = 0; x < boardSize; x++)
        {
            bool full = true;
            for (int y = 0; y < boardSize; y++)
                full &= occupied[x, y] || ShapeContainsCell(shape, originX, originY, x, y);
            if (!full) continue;

            for (int y = 0; y < boardSize; y++)
            {
                SetCellAppearance(x, y, completionPreview, true);
                AddPreviewCell(x, y);
            }
        }
    }

    private static bool ShapeContainsCell(Vector2Int[] shape, int originX, int originY, int x, int y)
    {
        foreach (Vector2Int point in shape)
            if (originX + point.x == x && originY + point.y == y)
                return true;
        return false;
    }

    private void AddPreviewCell(int x, int y)
    {
        Vector2Int point = new Vector2Int(x, y);
        if (!previewCells.Contains(point))
            previewCells.Add(point);
    }

    private bool TryGetPlacement(Vector2Int[] shape, Vector2 screenPosition, out int originX, out int originY)
    {
        originX = originY = 0;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                boardRect, screenPosition, null, out Vector2 local))
            return false;

        int maxX = 0;
        int maxY = 0;
        foreach (Vector2Int point in shape)
        {
            maxX = Mathf.Max(maxX, point.x);
            maxY = Mathf.Max(maxY, point.y);
        }

        float pitch = cellSize + BoardSpacing;
        float gridLeft = -boardRect.rect.width * 0.5f + BoardPadding;
        float gridBottom = -boardRect.rect.height * 0.5f + BoardPadding;
        int centerX = Mathf.RoundToInt((local.x - gridLeft - cellSize * 0.5f) / pitch);
        int centerY = Mathf.RoundToInt((local.y - gridBottom - cellSize * 0.5f) / pitch);
        originX = centerX - maxX / 2;
        originY = centerY - maxY / 2;
        return true;
    }

    private void EnsureCamera()
    {
        if (Camera.main != null)
        {
            if (FindAnyObjectByType<AudioListener>() == null)
                Camera.main.gameObject.AddComponent<AudioListener>();
            return;
        }

        GameObject cameraObject = new GameObject("Main Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        cameraObject.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        camera.orthographic = true;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        cameraObject.AddComponent<AudioListener>();
    }

    private void SetupAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.volume = 1f;
        audioSource.spatialBlend = 0f;
        clearSound = CreateClearSound();
        placeSound = CreateTone("PlaceSound", 420f, 0.10f, 0.5f);
        denySound = CreateDenySound();
    }

    private void BuildUi()
    {
        Canvas canvas = NewUi<Canvas>("Canvas", transform);
        canvasRect = canvas.GetComponent<RectTransform>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvas.gameObject.AddComponent<GraphicRaycaster>();

        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        Image bg = NewUi<Image>("Background", canvas.transform);
        Stretch(bg.rectTransform);
        bg.color = background;

        float safeTop = GetSafeTopOffset();
        Text title = MakeText(canvas.transform, "BLOCK BLAST", 42, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.16f, 1), new Vector2(0.16f, 1), new Vector2(310, 70), new Vector2(0, -65 - safeTop));
        title.color = accent;

        scoreText = MakeText(canvas.transform, "0", 84, FontStyle.Bold);
        SetRect(scoreText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(420, 100), new Vector2(0, -70 - safeTop));
        bestText = MakeText(canvas.transform, "BEST  0", 30, FontStyle.Bold);
        SetRect(bestText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(420, 55), new Vector2(0, -140 - safeTop));

        Button backToMenu = MakeButton(canvas.transform, "‹  BACK");
        SetRect(backToMenu.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(220, 70), new Vector2(130, -65 - safeTop));
        backToMenu.onClick.AddListener(ShowSettings);

        Image boardPanel = NewUi<Image>("Board", canvas.transform);
        boardRect = boardPanel.rectTransform;
        SetRect(boardRect, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(BoardPixels, BoardPixels), Vector2.zero);
        boardPanel.color = panel;

        GridLayoutGroup grid = boardPanel.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset((int)BoardPadding, (int)BoardPadding, (int)BoardPadding, (int)BoardPadding);
        grid.spacing = new Vector2(BoardSpacing, BoardSpacing);
        cellSize = (BoardPixels - BoardPadding * 2f - (boardSize - 1) * BoardSpacing) / boardSize;
        grid.cellSize = new Vector2(cellSize, cellSize);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = boardSize;
        grid.startCorner = GridLayoutGroup.Corner.LowerLeft;

        for (int y = 0; y < boardSize; y++)
        for (int x = 0; x < boardSize; x++)
        {
            Image cell = NewUi<Image>($"Cell_{x}_{y}", boardPanel.transform);
            cell.color = emptyCell;
            cells[x, y] = cell;
            Outline outline = cell.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.3f);
            outline.effectDistance = new Vector2(2f, -2f);

            Image highlight = NewUi<Image>("TopHighlight", cell.transform);
            SetBrickStrip(highlight.rectTransform, true);
            highlight.raycastTarget = false;
            highlight.gameObject.SetActive(false);
            cellHighlights[x, y] = highlight;

            Image shadow = NewUi<Image>("BottomShadow", cell.transform);
            SetBrickStrip(shadow.rectTransform, false);
            shadow.raycastTarget = false;
            shadow.gameObject.SetActive(false);
            cellShadows[x, y] = shadow;
        }

        Image tray = NewUi<Image>("PieceTray", canvas.transform);
        trayRect = tray.rectTransform;
        SetRect(trayRect, new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.12f), new Vector2(980, 300), Vector2.zero);
        tray.color = panel;

        Button reset = MakeButton(canvas.transform, "↻");
        SetRect(reset.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(125, 125), new Vector2(0, 70));
        reset.GetComponentInChildren<Text>().fontSize = 68;
        reset.onClick.AddListener(ShowResetDialog);

        overlay = NewUi<Image>("GameOverOverlay", canvas.transform).gameObject;
        Stretch(overlay.GetComponent<RectTransform>());
        overlay.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.1f, 0.92f);
        Text gameOver = MakeText(overlay.transform, "NO MORE MOVES", 70, FontStyle.Bold);
        SetRect(gameOver.rectTransform, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), new Vector2(900, 120), Vector2.zero);
        Button restart = MakeButton(overlay.transform, "PLAY AGAIN");
        SetRect(restart.GetComponent<RectTransform>(), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.43f), new Vector2(520, 130), Vector2.zero);
        restart.onClick.AddListener(StartNewGame);
        overlay.SetActive(false);
        BuildResetDialog(canvas.transform);
        BuildSettingsScreen(canvas.transform);
    }

    private void BuildSettingsScreen(Transform parent)
    {
        settingsScreen = NewUi<Image>("SettingsScreen", parent).gameObject;
        Stretch(settingsScreen.GetComponent<RectTransform>());
        settingsScreen.GetComponent<Image>().color = background;

        mainMenuContent = new GameObject("MainMenuContent", typeof(RectTransform));
        mainMenuContent.transform.SetParent(settingsScreen.transform, false);
        Stretch(mainMenuContent.GetComponent<RectTransform>());

        Text heading = MakeText(mainMenuContent.transform, "BLOCK BLAST", 92, FontStyle.Bold);
        SetRect(heading.rectTransform, new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.76f), new Vector2(900, 140), Vector2.zero);
        heading.color = accent;

        Button play = MakeButton(mainMenuContent.transform, "▶  PLAY");
        SetRect(play.GetComponent<RectTransform>(), new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(600, 135), Vector2.zero);
        play.onClick.AddListener(ApplySettingsAndPlay);

        Button openSettings = MakeButton(mainMenuContent.transform, "⚙  SETTINGS");
        SetRect(openSettings.GetComponent<RectTransform>(), new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), new Vector2(600, 115), Vector2.zero);

        settingsOptions = new GameObject("SettingsOptions", typeof(RectTransform));
        settingsOptions.transform.SetParent(settingsScreen.transform, false);
        RectTransform optionsRect = settingsOptions.GetComponent<RectTransform>();
        Stretch(optionsRect);

        Text settingsHeading = MakeText(settingsOptions.transform, "SETTINGS", 68, FontStyle.Bold);
        SetRect(settingsHeading.rectTransform, new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.86f), new Vector2(800, 100), Vector2.zero);
        settingsHeading.color = accent;

        Button back = MakeButton(settingsOptions.transform, "‹  BACK");
        SetRect(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(250, 85), new Vector2(150, -90));
        back.onClick.AddListener(ShowMainMenu);

        Text gridLabel = MakeText(settingsOptions.transform, "CHOOSE GRID SIZE", 42, FontStyle.Bold);
        SetRect(gridLabel.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), new Vector2(800, 80), Vector2.zero);
        int[] sizes = { 8, 10, 12, 15 };
        float[] sizeX = { -330f, -110f, 110f, 330f };
        for (int i = 0; i < sizes.Length; i++)
        {
            int size = sizes[i];
            Button button = MakeButton(settingsOptions.transform, $"{size} x {size}");
            SetRect(button.GetComponent<RectTransform>(), new Vector2(0.5f, 0.59f), new Vector2(0.5f, 0.59f), new Vector2(190, 90), new Vector2(sizeX[i], 0));
            button.onClick.AddListener(() =>
            {
                selectedSize = size;
                UpdateSelectionSummary();
            });
        }

        Text themeLabel = MakeText(settingsOptions.transform, "COLOUR THEME", 42, FontStyle.Bold);
        SetRect(themeLabel.rectTransform, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.46f), new Vector2(800, 80), Vector2.zero);
        string[] themes = { "OCEAN", "FOREST", "PURPLE" };
        float[] themeX = { -300f, 0f, 300f };
        for (int i = 0; i < themes.Length; i++)
        {
            int theme = i;
            Button button = MakeButton(settingsOptions.transform, themes[i]);
            SetRect(button.GetComponent<RectTransform>(), new Vector2(0.5f, 0.37f), new Vector2(0.5f, 0.37f), new Vector2(260, 90), new Vector2(themeX[i], 0));
            button.onClick.AddListener(() =>
            {
                selectedTheme = theme;
                UpdateSelectionSummary();
            });
        }

        selectionSummary = MakeText(settingsOptions.transform, string.Empty, 34, FontStyle.Bold);
        SetRect(selectionSummary.rectTransform, new Vector2(0.5f, 0.30f), new Vector2(0.5f, 0.30f), new Vector2(800, 60), Vector2.zero);
        selectionSummary.color = accent;
        UpdateSelectionSummary();

        Button sound = MakeButton(settingsOptions.transform, soundEnabled ? "SOUND: ON" : "SOUND: OFF");
        SetRect(sound.GetComponent<RectTransform>(), new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.24f), new Vector2(460, 100), Vector2.zero);
        Text soundText = sound.GetComponentInChildren<Text>();
        sound.onClick.AddListener(() =>
        {
            soundEnabled = !soundEnabled;
            soundText.text = soundEnabled ? "SOUND: ON" : "SOUND: OFF";
        });

        settingsOptions.SetActive(false);
        openSettings.onClick.AddListener(ShowSettingsOptions);
    }

    private void ShowMainMenu()
    {
        settingsScreen.SetActive(true);
        mainMenuContent.SetActive(true);
        settingsOptions.SetActive(false);
        settingsScreen.transform.SetAsLastSibling();
    }

    private void ShowSettingsOptions()
    {
        mainMenuContent.SetActive(false);
        settingsOptions.SetActive(true);
    }

    private void BuildResetDialog(Transform parent)
    {
        resetDialog = NewUi<Image>("ResetDialog", parent).gameObject;
        Stretch(resetDialog.GetComponent<RectTransform>());
        resetDialog.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.1f, 0.9f);

        Image panelImage = NewUi<Image>("ConfirmPanel", resetDialog.transform);
        SetRect(panelImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 440), Vector2.zero);
        panelImage.color = panel;

        Text prompt = MakeText(panelImage.transform, "RESET CURRENT GAME?", 50, FontStyle.Bold);
        SetRect(prompt.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), new Vector2(720, 100), Vector2.zero);

        Button cancel = MakeButton(panelImage.transform, "CANCEL");
        SetRect(cancel.GetComponent<RectTransform>(), new Vector2(0.28f, 0.28f), new Vector2(0.28f, 0.28f), new Vector2(290, 100), Vector2.zero);
        cancel.onClick.AddListener(() => resetDialog.SetActive(false));

        Button confirm = MakeButton(panelImage.transform, "RESET");
        SetRect(confirm.GetComponent<RectTransform>(), new Vector2(0.72f, 0.28f), new Vector2(0.72f, 0.28f), new Vector2(290, 100), Vector2.zero);
        confirm.onClick.AddListener(() =>
        {
            resetDialog.SetActive(false);
            StartNewGame();
        });
        resetDialog.SetActive(false);
    }

    private void ShowResetDialog()
    {
        resetDialog.SetActive(true);
        resetDialog.transform.SetAsLastSibling();
    }

    private void UpdateSelectionSummary()
    {
        if (selectionSummary == null)
            return;
        string[] names = { "OCEAN", "FOREST", "PURPLE" };
        selectionSummary.text = $"SELECTED: {selectedSize} x {selectedSize}  |  {names[selectedTheme]}";
    }

    private void ShowSettings()
    {
        ShowMainMenu();
    }

    private void ApplySettingsAndPlay()
    {
        PlayerPrefs.SetInt("GridSize", selectedSize);
        PlayerPrefs.SetInt("Theme", selectedTheme);
        PlayerPrefs.SetInt("SoundEnabled", soundEnabled ? 1 : 0);
        PlayerPrefs.Save();

        launchDirectlyIntoGame = true;
        new GameObject("BlockBlastGame").AddComponent<BlockBlastGame>();
        Destroy(gameObject);
    }

    private void StartNewGame()
    {
        score = 0;
        for (int x = 0; x < boardSize; x++)
        for (int y = 0; y < boardSize; y++)
        {
            occupied[x, y] = false;
            if (cells[x, y] != null) SetCellAppearance(x, y, emptyCell, false);
        }
        overlay.SetActive(false);
        UpdateScore();
        DealPieces();
    }

    private void DealPieces()
    {
        foreach (DraggablePiece oldPiece in trayPieces)
            if (oldPiece != null) Destroy(oldPiece.gameObject);
        trayPieces.Clear();

        remainingPieces = 3;
        dealColorOffset = Random.Range(0, 6);
        float[] xPositions = { -320f, 0f, 320f };
        for (int i = 0; i < 3; i++)
        {
            Vector2Int[] shape = Shapes[Random.Range(0, Shapes.Length)];
            GameObject pieceObject = new GameObject($"Piece_{i}", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(DraggablePiece));
            pieceObject.transform.SetParent(trayRect, false);
            pieceObject.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.001f);
            RectTransform rect = pieceObject.GetComponent<RectTransform>();
            SetRect(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(260, 250), new Vector2(xPositions[i], 0));

            DraggablePiece piece = pieceObject.GetComponent<DraggablePiece>();
            piece.Initialize(this, shape, GetPieceColor(i));
            trayPieces.Add(piece);
        }
        CheckGameOver();
    }

    private bool CanPlace(Vector2Int[] shape, int originX, int originY)
    {
        foreach (Vector2Int point in shape)
        {
            int x = originX + point.x;
            int y = originY + point.y;
            if (x < 0 || x >= boardSize || y < 0 || y >= boardSize || occupied[x, y])
                return false;
        }
        return true;
    }

    private bool FindCompletedLines(out List<int> rows, out List<int> columns)
    {
        rows = new List<int>();
        columns = new List<int>();
        for (int y = 0; y < boardSize; y++)
        {
            bool full = true;
            for (int x = 0; x < boardSize; x++) full &= occupied[x, y];
            if (full) rows.Add(y);
        }
        for (int x = 0; x < boardSize; x++)
        {
            bool full = true;
            for (int y = 0; y < boardSize; y++) full &= occupied[x, y];
            if (full) columns.Add(x);
        }
        return rows.Count > 0 || columns.Count > 0;
    }

    private IEnumerator AnimateAndClearLines(List<int> rows, List<int> columns)
    {
        isClearing = true;
        if (soundEnabled)
            audioSource.PlayOneShot(clearSound);

        for (int flash = 0; flash < 3; flash++)
        {
            Color color = flash % 2 == 0 ? clearHighlight : blockColor;
            SetLineColors(rows, columns, color);
            yield return new WaitForSeconds(0.09f);
        }

        foreach (int y in rows)
        for (int x = 0; x < boardSize; x++)
            ClearCell(x, y);
        foreach (int x in columns)
        for (int y = 0; y < boardSize; y++)
            ClearCell(x, y);

        int lineCount = rows.Count + columns.Count;
        score += lineCount * lineCount * 10;
        UpdateScore();
        isClearing = false;
        ContinueAfterPlacement();
    }

    private void SetLineColors(List<int> rows, List<int> columns, Color color)
    {
        foreach (int y in rows)
        for (int x = 0; x < boardSize; x++)
            SetCellAppearance(x, y, color, true);
        foreach (int x in columns)
        for (int y = 0; y < boardSize; y++)
            SetCellAppearance(x, y, color, true);
    }

    private void ContinueAfterPlacement()
    {
        if (remainingPieces == 0)
            DealPieces();
        else
            CheckGameOver();
    }

    private void ShowFloatingPoints(int points)
    {
        Text pointsText = MakeText(canvasRect, $"+{points}", 58, FontStyle.Bold);
        pointsText.color = accent;
        SetRect(
            pointsText.rectTransform,
            new Vector2(0.5f, 0.55f),
            new Vector2(0.5f, 0.55f),
            new Vector2(500, 100),
            new Vector2(0f, BoardPixels * 0.5f + 70f));
        pointsText.transform.SetAsLastSibling();
        StartCoroutine(AnimateFloatingPoints(pointsText));
    }

    private IEnumerator AnimateFloatingPoints(Text pointsText)
    {
        const float duration = 0.9f;
        Vector2 start = pointsText.rectTransform.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < duration && pointsText != null)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            pointsText.rectTransform.anchoredPosition = start + Vector2.up * (90f * progress);
            Color color = accent;
            color.a = 1f - progress;
            pointsText.color = color;
            yield return null;
        }

        if (pointsText != null)
            Destroy(pointsText.gameObject);
    }

    private void ClearCell(int x, int y)
    {
        occupied[x, y] = false;
        SetCellAppearance(x, y, emptyCell, false);
    }

    private Color GetPieceColor(int index)
    {
        Color[][] palettes =
        {
            new[] { Hex("#49B6FF"), Hex("#FF6F91"), Hex("#FFD45A"), Hex("#7BE495"), Hex("#B98CFF"), Hex("#FF9F43") },
            new[] { Hex("#50D890"), Hex("#F7C948"), Hex("#46C2CB"), Hex("#FF7B72"), Hex("#9AE66E"), Hex("#E8A0BF") },
            new[] { Hex("#D879FF"), Hex("#FF7AA2"), Hex("#FFB45E"), Hex("#72D6FF"), Hex("#9D8CFF"), Hex("#7EE0B8") }
        };
        Color[] palette = palettes[Mathf.Clamp(selectedTheme, 0, palettes.Length - 1)];
        return palette[(index + dealColorOffset) % palette.Length];
    }

    private void SetCellAppearance(int x, int y, Color color, bool filled)
    {
        cells[x, y].color = color;
        cellHighlights[x, y].gameObject.SetActive(filled);
        cellShadows[x, y].gameObject.SetActive(filled);
        if (!filled)
            return;

        cellHighlights[x, y].color = Tint(color, 0.38f);
        cellShadows[x, y].color = Shade(color, 0.42f);
    }

    private static void SetBrickStrip(RectTransform rect, bool top)
    {
        rect.anchorMin = new Vector2(0.08f, top ? 0.72f : 0.06f);
        rect.anchorMax = new Vector2(0.92f, top ? 0.93f : 0.27f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public static Color Tint(Color color, float amount)
    {
        return Color.Lerp(color, Color.white, amount);
    }

    public static Color Shade(Color color, float amount)
    {
        return Color.Lerp(color, Color.black, amount);
    }

    private void CheckGameOver()
    {
        foreach (DraggablePiece piece in trayPieces)
        {
            if (piece == null || piece.IsPlaced) continue;
            for (int x = 0; x < boardSize; x++)
            for (int y = 0; y < boardSize; y++)
                if (CanPlace(piece.Shape, x, y)) return;
        }
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
    }

    private void UpdateScore()
    {
        int best = Mathf.Max(score, PlayerPrefs.GetInt("BestScore", 0));
        PlayerPrefs.SetInt("BestScore", best);
        scoreText.text = score.ToString();
        bestText.text = $"BEST  {best}";
    }

    private static AudioClip CreateClearSound()
    {
        const int sampleRate = 44100;
        const float duration = 0.28f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float progress = time / duration;
            float frequency = Mathf.Lerp(520f, 1100f, progress);
            float envelope = Mathf.Sin(Mathf.PI * progress) * (1f - progress);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * time) * envelope * 0.35f;
        }

        AudioClip clip = AudioClip.Create("LineClearSound", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateTone(string name, float frequency, float duration, float volume)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float progress = i / (float)sampleCount;
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * i / sampleRate) * (1f - progress) * volume;
        }
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateDenySound()
    {
        const int sampleRate = 44100;
        const float duration = 0.18f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float progress = time / duration;
            float frequency = Mathf.Lerp(230f, 110f, progress);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * time) * (1f - progress) * 0.45f;
        }
        AudioClip clip = AudioClip.Create("DenySound", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float GetSafeTopOffset()
    {
        if (Screen.height <= 0)
            return 45f;
        float unsafePixels = Screen.height - Screen.safeArea.yMax;
        return unsafePixels * (1920f / Screen.height) + 45f;
    }

    private Button MakeButton(Transform parent, string label)
    {
        Image image = NewUi<Image>("RestartButton", parent);
        image.color = accent;
        Button button = image.gameObject.AddComponent<Button>();
        Text text = MakeText(image.transform, label, 42, FontStyle.Bold);
        Stretch(text.rectTransform);
        text.color = background;
        return button;
    }

    private Text MakeText(Transform parent, string value, int size, FontStyle style)
    {
        Text text = NewUi<Text>("Text", parent);
        text.text = value;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = textColor;
        return text;
    }

    private static T NewUi<T>(string name, Transform parent) where T : Component
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(T));
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<T>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 size, Vector2 position)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static Vector2Int P(int x, int y) => new Vector2Int(x, y);

    private static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString(value, out Color color);
        return color;
    }
}
