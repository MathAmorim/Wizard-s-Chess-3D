using System;
using System.Collections.Generic;
using Godot;
using WizardsChess.AI;
using WizardsChess.Core;

namespace WizardsChess.UI;

public enum DisplayScreenMode
{
    Windowed,
    BorderlessFullscreen,
    ExclusiveFullscreen
}

public enum GameOverOutcome
{
    Victory,
    Defeat,
    Draw
}

public readonly record struct GameOverInfo(
    GameOverOutcome Outcome,
    string Title,
    string Subtitle,
    int TotalPlies,
    int CapturedByWhite,
    int CapturedByBlack);

public partial class HudController : CanvasLayer
{
    public event Action<PieceColor>? SideControllerToggled;
    public event Action<AiDifficulty>? DifficultyChanged;
    public event Action? UndoRequested;
    public event Action? CameraCycleRequested;
    public event Action? SoundToggled;
    public event Action? ResetRequested;
    public event Action? QuitRequested;
    public event Action<DisplayScreenMode>? DisplayModeChanged;
    public event Action<bool>? ShowFpsToggled;
    public event Action<bool>? ShowHintsToggled;
    public event Action<float>? MasterVolumeChanged;
    public event Action<float>? AmbientVolumeChanged;
    public event Action<float>? SfxVolumeChanged;
    public event Action? CopyPgnRequested;
    public event Action? SavePgnRequested;
    public event Action<string, string>? MoveLogHovered;
    public event Action? MoveLogHoverExited;
    public event Action<string, string>? MoveLogClicked;

    // Top Bar
    private Label _playerSideLabel = null!;
    private ColorRect _playerSideDot = null!;
    private ColorRect _turnDot = null!;
    private Label _statusLabel = null!;
    private Label _capturedByWhiteLabel = null!;
    private Label _capturedByBlackLabel = null!;
    private Label _telemetryLabel = null!;

    private Button _btnCtrlWhite = null!;
    private Button _btnCtrlBlack = null!;
    private Button _btnUndo = null!;
    private Button _btnLogToggle = null!;
    private Button _btnCamera = null!;
    private Button _btnSound = null!;

    // FPS Counter & Bottom Hint
    private PanelContainer _fpsPanel = null!;
    private Label _fpsLabel = null!;
    private PanelContainer _hintPanel = null!;
    private float _fpsAccum;

    // Move Log Card (incremental append for zero hitching)
    private PanelContainer _moveLogPanel = null!;
    private Button _btnCopyPgn = null!;
    private Button _btnLogCollapse = null!;
    private HBoxContainer _logColumnsHeader = null!;
    private ScrollContainer _moveLogScroll = null!;
    private VBoxContainer _moveLogBody = null!;
    private Label _lastMoveSummary = null!;
    private Label _gamePhaseBadge = null!;
    private int _renderedMoveCount;
    private HBoxContainer? _lastTurnRow;
    private Control? _lastRowPlaceholder;
    private Button? _lastLatestButton;

    // Toast
    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private float _toastTimer;
    private float _pgnResetTimer;

    // ESC Overlay: Pause Menu & 3-Tab Settings
    private Control _escOverlay = null!;
    private PanelContainer _pauseMenuCard = null!;
    private PanelContainer _settingsCard = null!;
    private Button _tabBtnScreen = null!;
    private Button _tabBtnGame = null!;
    private Button _tabBtnAudio = null!;
    private Control _tabContentScreen = null!;
    private Control _tabContentGame = null!;
    private Control _tabContentAudio = null!;

    // Settings -> Screen
    private Button _btnModeWindowed = null!;
    private Button _btnModeBorderless = null!;
    private Button _btnModeFullscreen = null!;
    private CheckButton _chkShowFps = null!;
    private CheckButton _chkShowHints = null!;

    // Settings -> Game
    private Button _btnDiffEasy = null!;
    private Button _btnDiffMedium = null!;
    private Button _btnDiffMaster = null!;
    private Label _diffDescriptionLabel = null!;

    // Settings -> Audio
    private HSlider _sliderMaster = null!;
    private Label _lblMasterPct = null!;
    private HSlider _sliderAmbient = null!;
    private Label _lblAmbientPct = null!;
    private HSlider _sliderSfx = null!;
    private Label _lblSfxPct = null!;

    // Game Over Overlay
    private Control _gameOverOverlay = null!;
    private PanelContainer _gameOverCard = null!;
    private Label _gameOverIcon = null!;
    private Label _gameOverTitle = null!;
    private Label _gameOverSubtitle = null!;
    private Label _gameOverStats = null!;
    private Button _btnGameOverCopyPgn = null!;
    private Button _btnShowResultFloating = null!;
    private float _gameOverCopyResetTimer;

    public bool IsPauseMenuOpen => _escOverlay != null && _escOverlay.Visible;
    public bool IsGameOverOverlayOpen => _gameOverOverlay != null && _gameOverOverlay.Visible;

    private bool _logPanelVisible = true;
    private bool _logCollapsed;

    public override void _Ready()
    {
        Layer = 10;
        BuildHud();
    }

    private void BuildHud()
    {
        var root = new Control
        {
            Name = "HudRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        BuildTopBar(root);
        BuildFpsCounter(root);
        BuildMoveLogCard(root);
        BuildToast(root);
        BuildBottomHint(root);
        BuildGameOverOverlay(root);
        BuildEscAndSettings(root);
    }

    private void BuildTopBar(Control root)
    {
        var topBar = new PanelContainer { Name = "TopBar" };
        topBar.AddThemeStyleboxOverride("panel", MakeGlassStyle(24, new Color(0.094f, 0.094f, 0.125f, 0.86f)));
        topBar.AnchorLeft = 0.015f;
        topBar.AnchorRight = 0.985f;
        topBar.AnchorTop = 0f;
        topBar.AnchorBottom = 0f;
        topBar.OffsetTop = 10f;
        topBar.OffsetBottom = 72f;
        root.AddChild(topBar);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 6);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        topBar.AddChild(margin);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        margin.AddChild(row);

        // Left: Brand + Side + Turn Status
        var leftBox = new HBoxContainer();
        leftBox.AddThemeConstantOverride("separation", 10);
        row.AddChild(leftBox);

        var brandIcon = new Label
        {
            Text = "♜",
            VerticalAlignment = VerticalAlignment.Center
        };
        brandIcon.AddThemeFontSizeOverride("font_size", 26);
        brandIcon.AddThemeColorOverride("font_color", Color.FromHtml("#fcd34d"));
        leftBox.AddChild(brandIcon);

        var titleCol = new VBoxContainer();
        titleCol.AddThemeConstantOverride("separation", 2);
        leftBox.AddChild(titleCol);

        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 8);
        titleCol.AddChild(titleRow);

        var titleLbl = new Label { Text = "WIZARD'S CHESS" };
        titleLbl.AddThemeFontSizeOverride("font_size", 15);
        titleLbl.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        titleRow.AddChild(titleLbl);

        var sideBadge = new PanelContainer();
        sideBadge.AddThemeStyleboxOverride("panel", MakeGlassStyle(12, new Color(1f, 1f, 1f, 0.08f)));
        titleRow.AddChild(sideBadge);

        var sideBadgeRow = new HBoxContainer();
        sideBadgeRow.AddThemeConstantOverride("separation", 6);
        var sideMargin = new MarginContainer();
        sideMargin.AddThemeConstantOverride("margin_left", 8);
        sideMargin.AddThemeConstantOverride("margin_right", 8);
        sideMargin.AddThemeConstantOverride("margin_top", 1);
        sideMargin.AddThemeConstantOverride("margin_bottom", 1);
        sideMargin.AddChild(sideBadgeRow);
        sideBadge.AddChild(sideMargin);

        _playerSideDot = new ColorRect { CustomMinimumSize = new Vector2(10, 10), Color = Colors.White };
        sideBadgeRow.AddChild(_playerSideDot);
        _playerSideLabel = new Label { Text = "Você: Mármore" };
        _playerSideLabel.AddThemeFontSizeOverride("font_size", 12);
        _playerSideLabel.AddThemeColorOverride("font_color", Color.FromHtml("#e7e5e4"));
        sideBadgeRow.AddChild(_playerSideLabel);

        var statusRow = new HBoxContainer();
        statusRow.AddThemeConstantOverride("separation", 6);
        titleCol.AddChild(statusRow);

        _turnDot = new ColorRect { CustomMinimumSize = new Vector2(10, 10), Color = Colors.White };
        statusRow.AddChild(_turnDot);
        _statusLabel = new Label { Text = "Vez do Mármore (Sua Vez)" };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        _statusLabel.AddThemeColorOverride("font_color", Color.FromHtml("#e7e5e4"));
        statusRow.AddChild(_statusLabel);

        // Center: Shattered Tally & AI Telemetry
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        var telemetryPill = new PanelContainer();
        telemetryPill.AddThemeStyleboxOverride("panel", MakeGlassStyle(16, new Color(0f, 0f, 0f, 0.38f)));
        row.AddChild(telemetryPill);

        var teleMargin = new MarginContainer();
        teleMargin.AddThemeConstantOverride("margin_left", 12);
        teleMargin.AddThemeConstantOverride("margin_right", 12);
        teleMargin.AddThemeConstantOverride("margin_top", 4);
        teleMargin.AddThemeConstantOverride("margin_bottom", 4);
        telemetryPill.AddChild(teleMargin);

        var teleRow = new HBoxContainer();
        teleRow.AddThemeConstantOverride("separation", 10);
        teleMargin.AddChild(teleRow);

        _capturedByWhiteLabel = new Label { Text = "⚪ 0" };
        _capturedByWhiteLabel.AddThemeFontSizeOverride("font_size", 13);
        _capturedByWhiteLabel.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        _capturedByWhiteLabel.TooltipText = "Peças de Obsidiana despedaçadas pelas Brancas";
        teleRow.AddChild(_capturedByWhiteLabel);

        _capturedByBlackLabel = new Label { Text = "🟣 0" };
        _capturedByBlackLabel.AddThemeFontSizeOverride("font_size", 13);
        _capturedByBlackLabel.AddThemeColorOverride("font_color", Color.FromHtml("#d8b4fe"));
        _capturedByBlackLabel.TooltipText = "Peças de Mármore despedaçadas pelas Pretas";
        teleRow.AddChild(_capturedByBlackLabel);

        _telemetryLabel = new Label { Text = "IA: d=3+Q • 0 nós • 0.0" };
        _telemetryLabel.AddThemeFontSizeOverride("font_size", 12);
        _telemetryLabel.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        teleRow.AddChild(_telemetryLabel);

        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        // Right: Side Controllers, Undo, Log, Camera, Sound (Difficulty & Reset moved to ESC menu)
        var controlsRow = new HBoxContainer();
        controlsRow.AddThemeConstantOverride("separation", 6);
        row.AddChild(controlsRow);

        _btnCtrlWhite = MakePillButton("⚪ Você", "Alternar controle das Brancas (Mármore) entre Você e IA");
        _btnCtrlWhite.CustomMinimumSize = new Vector2(92f, 34f);
        _btnCtrlWhite.Pressed += () => SideControllerToggled?.Invoke(PieceColor.White);
        controlsRow.AddChild(_btnCtrlWhite);

        var vsLbl = new Label { Text = "vs", VerticalAlignment = VerticalAlignment.Center };
        vsLbl.AddThemeFontSizeOverride("font_size", 12);
        vsLbl.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.4f));
        controlsRow.AddChild(vsLbl);

        _btnCtrlBlack = MakePillButton("🟣 IA", "Alternar controle das Pretas (Obsidiana) entre Você e IA");
        _btnCtrlBlack.CustomMinimumSize = new Vector2(92f, 34f);
        _btnCtrlBlack.Pressed += () => SideControllerToggled?.Invoke(PieceColor.Black);
        controlsRow.AddChild(_btnCtrlBlack);

        _btnUndo = MakePillButton("↶ Voltar", "Voltar lance (Ctrl+Z)");
        _btnUndo.CustomMinimumSize = new Vector2(94f, 34f);
        _btnUndo.Pressed += () => UndoRequested?.Invoke();
        controlsRow.AddChild(_btnUndo);

        _btnLogToggle = MakePillButton("📜 Lances (0)", "Mostrar / Ocultar Histórico de Lances");
        _btnLogToggle.CustomMinimumSize = new Vector2(136f, 34f);
        _btnLogToggle.Pressed += ToggleLogPanel;
        controlsRow.AddChild(_btnLogToggle);

        _btnCamera = MakePillButton("🎥 Cathedral", "Alternar ângulo da câmera");
        _btnCamera.CustomMinimumSize = new Vector2(156f, 34f);
        _btnCamera.Pressed += () => CameraCycleRequested?.Invoke();
        controlsRow.AddChild(_btnCamera);

        _btnSound = MakePillButton("🔊", "Ativar / Silenciar áudio geral");
        _btnSound.CustomMinimumSize = new Vector2(42f, 34f);
        _btnSound.Pressed += () => SoundToggled?.Invoke();
        controlsRow.AddChild(_btnSound);
    }

    private void BuildFpsCounter(Control root)
    {
        _fpsPanel = new PanelContainer
        {
            Name = "FpsPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _fpsPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(12, new Color(0.08f, 0.08f, 0.12f, 0.82f), new Color(0.22f, 0.74f, 0.97f, 0.45f)));
        _fpsPanel.AnchorLeft = 0f;
        _fpsPanel.AnchorTop = 0f;
        _fpsPanel.OffsetLeft = 20f;
        _fpsPanel.OffsetTop = 82f;
        _fpsPanel.OffsetRight = 118f;
        _fpsPanel.OffsetBottom = 114f;
        root.AddChild(_fpsPanel);

        _fpsLabel = new Label
        {
            Text = "60 FPS",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _fpsLabel.AddThemeFontSizeOverride("font_size", 13);
        _fpsLabel.AddThemeColorOverride("font_color", Color.FromHtml("#7dd3fc"));
        _fpsPanel.AddChild(_fpsLabel);
    }

    private void BuildMoveLogCard(Control root)
    {
        _moveLogPanel = new PanelContainer { Name = "MoveLogPanel" };
        _moveLogPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(18, new Color(0.094f, 0.094f, 0.125f, 0.86f)));
        _moveLogPanel.AnchorLeft = 1f;
        _moveLogPanel.AnchorRight = 1f;
        _moveLogPanel.AnchorTop = 0f;
        _moveLogPanel.AnchorBottom = 1f;
        _moveLogPanel.OffsetLeft = -336f;
        _moveLogPanel.OffsetRight = -18f;
        _moveLogPanel.OffsetTop = 82f;
        _moveLogPanel.OffsetBottom = -62f;
        root.AddChild(_moveLogPanel);

        var cardVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        cardVBox.AddThemeConstantOverride("separation", 0);
        _moveLogPanel.AddChild(cardVBox);

        // Header
        var headerMargin = new MarginContainer();
        headerMargin.AddThemeConstantOverride("margin_left", 14);
        headerMargin.AddThemeConstantOverride("margin_right", 14);
        headerMargin.AddThemeConstantOverride("margin_top", 10);
        headerMargin.AddThemeConstantOverride("margin_bottom", 8);
        cardVBox.AddChild(headerMargin);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 6);
        headerMargin.AddChild(headerRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hTitle = new Label { Text = "HISTÓRICO DE LANCES" };
        hTitle.AddThemeFontSizeOverride("font_size", 14);
        hTitle.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        titleCol.AddChild(hTitle);

        var hSub = new Label { Text = "Passe o mouse para destacar no 3D" };
        hSub.AddThemeFontSizeOverride("font_size", 11);
        hSub.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
        titleCol.AddChild(hSub);
        headerRow.AddChild(titleCol);

        _btnCopyPgn = MakePillButton("📋 PGN", "Copiar partida em PGN para a área de transferência");
        _btnCopyPgn.Pressed += () =>
        {
            CopyPgnRequested?.Invoke();
            _btnCopyPgn.Text = "✓ Copiado!";
            _pgnResetTimer = 1.8f;
        };
        headerRow.AddChild(_btnCopyPgn);

        _btnLogCollapse = MakePillButton("▲", "Minimizar / Expandir Histórico");
        _btnLogCollapse.Pressed += ToggleLogCollapse;
        headerRow.AddChild(_btnLogCollapse);

        // Columns Header
        _logColumnsHeader = new HBoxContainer();
        var colMargin = new MarginContainer();
        colMargin.AddThemeConstantOverride("margin_left", 14);
        colMargin.AddThemeConstantOverride("margin_right", 14);
        colMargin.AddThemeConstantOverride("margin_top", 4);
        colMargin.AddThemeConstantOverride("margin_bottom", 4);
        colMargin.AddChild(_logColumnsHeader);
        cardVBox.AddChild(colMargin);

        var cNum = new Label { Text = "#", CustomMinimumSize = new Vector2(32, 0) };
        var cWhite = new Label { Text = "⚪ MÁRMORE", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var cBlack = new Label { Text = "🟣 OBSIDIANA", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (Label l in new[] { cNum, cWhite, cBlack })
        {
            l.AddThemeFontSizeOverride("font_size", 11);
            l.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
            _logColumnsHeader.AddChild(l);
        }

        // Scrollable Body
        _moveLogScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        cardVBox.AddChild(_moveLogScroll);

        var bodyMargin = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        bodyMargin.AddThemeConstantOverride("margin_left", 10);
        bodyMargin.AddThemeConstantOverride("margin_right", 10);
        bodyMargin.AddThemeConstantOverride("margin_top", 6);
        bodyMargin.AddThemeConstantOverride("margin_bottom", 6);
        _moveLogScroll.AddChild(bodyMargin);

        _moveLogBody = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _moveLogBody.AddThemeConstantOverride("separation", 5);
        bodyMargin.AddChild(_moveLogBody);

        // Footer
        var footerMargin = new MarginContainer();
        footerMargin.AddThemeConstantOverride("margin_left", 14);
        footerMargin.AddThemeConstantOverride("margin_right", 14);
        footerMargin.AddThemeConstantOverride("margin_top", 8);
        footerMargin.AddThemeConstantOverride("margin_bottom", 10);
        cardVBox.AddChild(footerMargin);

        var footerRow = new HBoxContainer();
        footerMargin.AddChild(footerRow);

        _lastMoveSummary = new Label
        {
            Text = "Aguardando abertura...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _lastMoveSummary.AddThemeFontSizeOverride("font_size", 12);
        _lastMoveSummary.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        footerRow.AddChild(_lastMoveSummary);

        _gamePhaseBadge = new Label { Text = "Abertura" };
        _gamePhaseBadge.AddThemeFontSizeOverride("font_size", 11);
        _gamePhaseBadge.AddThemeColorOverride("font_color", Color.FromHtml("#d6d3d1"));
        footerRow.AddChild(_gamePhaseBadge);
    }

    private void BuildToast(Control root)
    {
        _toastPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _toastPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(20, new Color(0.12f, 0.11f, 0.16f, 0.94f), Color.FromHtml("#fbbf24")));
        _toastPanel.AnchorLeft = 0.5f;
        _toastPanel.AnchorRight = 0.5f;
        _toastPanel.AnchorTop = 0f;
        _toastPanel.AnchorBottom = 0f;
        _toastPanel.OffsetLeft = -260f;
        _toastPanel.OffsetRight = 260f;
        _toastPanel.OffsetTop = 82f;
        _toastPanel.OffsetBottom = 122f;
        root.AddChild(_toastPanel);

        _toastLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _toastLabel.AddThemeFontSizeOverride("font_size", 14);
        _toastLabel.AddThemeColorOverride("font_color", Color.FromHtml("#fef3c7"));
        _toastPanel.AddChild(_toastLabel);
    }

    private void BuildBottomHint(Control root)
    {
        _hintPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _hintPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(18, new Color(0.094f, 0.094f, 0.125f, 0.80f)));
        _hintPanel.AnchorLeft = 0.5f;
        _hintPanel.AnchorRight = 0.5f;
        _hintPanel.AnchorTop = 1f;
        _hintPanel.AnchorBottom = 1f;
        _hintPanel.OffsetLeft = -390f;
        _hintPanel.OffsetRight = 390f;
        _hintPanel.OffsetTop = -48f;
        _hintPanel.OffsetBottom = -12f;
        root.AddChild(_hintPanel);

        var hintLbl = new Label
        {
            Text = "Arraste ou clique nas peças  •  Arraste fora para girar câmera  •  Scroll: Zoom  •  Ctrl+Z: Voltar  •  ESC: Menu",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        hintLbl.AddThemeFontSizeOverride("font_size", 13);
        hintLbl.AddThemeColorOverride("font_color", Color.FromHtml("#e7e5e4"));
        _hintPanel.AddChild(hintLbl);
    }

    private void BuildGameOverOverlay(Control root)
    {
        // Floating pill shown while inspecting the finished board
        _btnShowResultFloating = MakePillButton("🏆 Ver Resultado", "Reabrir tela de finalização da partida", accentAmber: true);
        _btnShowResultFloating.Visible = false;
        _btnShowResultFloating.AnchorLeft = 0.5f;
        _btnShowResultFloating.AnchorRight = 0.5f;
        _btnShowResultFloating.AnchorTop = 0f;
        _btnShowResultFloating.AnchorBottom = 0f;
        _btnShowResultFloating.OffsetLeft = -95f;
        _btnShowResultFloating.OffsetRight = 95f;
        _btnShowResultFloating.OffsetTop = 82f;
        _btnShowResultFloating.OffsetBottom = 118f;
        _btnShowResultFloating.Pressed += () =>
        {
            _gameOverOverlay.Visible = true;
            _btnShowResultFloating.Visible = false;
        };
        root.AddChild(_btnShowResultFloating);

        _gameOverOverlay = new ColorRect
        {
            Name = "GameOverOverlay",
            Color = new Color(0.03f, 0.03f, 0.06f, 0.72f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _gameOverOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_gameOverOverlay);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _gameOverOverlay.AddChild(center);

        _gameOverCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(430f, 0f)
        };
        _gameOverCard.AddThemeStyleboxOverride("panel", MakeGlassStyle(24, new Color(0.10f, 0.10f, 0.14f, 0.96f), Color.FromHtml("#fbbf24")));
        center.AddChild(_gameOverCard);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_right", 28);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        _gameOverCard.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        margin.AddChild(vbox);

        _gameOverIcon = new Label
        {
            Text = "🏆",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _gameOverIcon.AddThemeFontSizeOverride("font_size", 42);
        vbox.AddChild(_gameOverIcon);

        _gameOverTitle = new Label
        {
            Text = "XEQUE-MATE!",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _gameOverTitle.AddThemeFontSizeOverride("font_size", 24);
        _gameOverTitle.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        vbox.AddChild(_gameOverTitle);

        _gameOverSubtitle = new Label
        {
            Text = "Mármore (Brancas) venceu a partida!",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _gameOverSubtitle.AddThemeFontSizeOverride("font_size", 14);
        _gameOverSubtitle.AddThemeColorOverride("font_color", Color.FromHtml("#e7e5e4"));
        vbox.AddChild(_gameOverSubtitle);

        _gameOverStats = new Label
        {
            Text = "0 lances  •  ⚪ 0  •  🟣 0",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _gameOverStats.AddThemeFontSizeOverride("font_size", 13);
        _gameOverStats.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
        vbox.AddChild(_gameOverStats);

        vbox.AddChild(new HSeparator());

        // Row: Copy PGN + Save .PGN file
        var exportRow = new HBoxContainer();
        exportRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(exportRow);

        _btnGameOverCopyPgn = MakeMenuButton("📋  Copiar PGN", new Color(1f, 1f, 1f, 0.08f), new Color(1f, 1f, 1f, 0.18f), Color.FromHtml("#f5f5f4"));
        _btnGameOverCopyPgn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnGameOverCopyPgn.Pressed += () =>
        {
            CopyPgnRequested?.Invoke();
            _btnGameOverCopyPgn.Text = "✓  Copiado!";
            _gameOverCopyResetTimer = 1.8f;
        };
        exportRow.AddChild(_btnGameOverCopyPgn);

        var btnSavePgn = MakeMenuButton("💾  Salvar .PGN", new Color(0.38f, 0.65f, 0.98f, 0.18f), new Color(0.58f, 0.77f, 0.99f, 0.45f), Color.FromHtml("#e0f2fe"));
        btnSavePgn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        btnSavePgn.Pressed += () => SavePgnRequested?.Invoke();
        exportRow.AddChild(btnSavePgn);

        var btnInspect = MakeMenuButton("👁  Olhar Tabuleiro", new Color(1f, 1f, 1f, 0.08f), new Color(1f, 1f, 1f, 0.18f), Color.FromHtml("#f5f5f4"));
        btnInspect.Pressed += () =>
        {
            _gameOverOverlay.Visible = false;
            _btnShowResultFloating.Visible = true;
        };
        vbox.AddChild(btnInspect);

        var btnRestart = MakeMenuButton("↻  Reiniciar Partida", new Color(0.98f, 0.75f, 0.14f, 0.22f), new Color(0.99f, 0.83f, 0.30f, 0.50f), Color.FromHtml("#fde68a"));
        btnRestart.Pressed += () =>
        {
            HideGameOver();
            ResetRequested?.Invoke();
        };
        vbox.AddChild(btnRestart);
    }

    public void ShowGameOver(GameOverInfo info)
    {
        Color accent = info.Outcome switch
        {
            GameOverOutcome.Victory => Color.FromHtml("#fbbf24"),
            GameOverOutcome.Defeat => Color.FromHtml("#f43f5e"),
            _ => Color.FromHtml("#38bdf8")
        };

        _gameOverIcon.Text = info.Outcome switch
        {
            GameOverOutcome.Victory => "🏆",
            GameOverOutcome.Defeat => "💀",
            _ => "⚖"
        };
        _gameOverTitle.Text = info.Title;
        _gameOverTitle.AddThemeColorOverride("font_color", accent);
        _gameOverSubtitle.Text = info.Subtitle;
        _gameOverStats.Text = $"{info.TotalPlies} lances  •  ⚪ {info.CapturedByWhite} despedaçadas  •  🟣 {info.CapturedByBlack} despedaçadas";
        _gameOverCard.AddThemeStyleboxOverride("panel", MakeGlassStyle(24, new Color(0.10f, 0.10f, 0.14f, 0.96f), accent));

        _btnShowResultFloating.Visible = false;
        _gameOverOverlay.Visible = true;
    }

    public void HideGameOver()
    {
        if (_gameOverOverlay != null) _gameOverOverlay.Visible = false;
        if (_btnShowResultFloating != null) _btnShowResultFloating.Visible = false;
    }

    private void BuildEscAndSettings(Control root)
    {
        _escOverlay = new ColorRect
        {
            Name = "EscOverlay",
            Color = new Color(0.03f, 0.03f, 0.06f, 0.72f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _escOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_escOverlay);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _escOverlay.AddChild(center);

        BuildPauseMenuCard(center);
        BuildSettingsCard(center);
    }

    private void BuildPauseMenuCard(CenterContainer center)
    {
        _pauseMenuCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(360f, 0f)
        };
        _pauseMenuCard.AddThemeStyleboxOverride("panel", MakeGlassStyle(24, new Color(0.10f, 0.10f, 0.14f, 0.96f), Color.FromHtml("#fbbf24")));
        center.AddChild(_pauseMenuCard);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 26);
        margin.AddThemeConstantOverride("margin_right", 26);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        _pauseMenuCard.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        margin.AddChild(vbox);

        var title = new Label
        {
            Text = "♜  WIZARD'S CHESS",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        vbox.AddChild(title);

        var subtitle = new Label
        {
            Text = "Menu de Pausa",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        subtitle.AddThemeFontSizeOverride("font_size", 13);
        subtitle.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
        vbox.AddChild(subtitle);

        vbox.AddChild(new HSeparator());

        // Exact requested order: Continuar -> Reiniciar -> Configurações -> Sair
        var btnResume = MakeMenuButton("▶  Continuar Partida", new Color(1f, 1f, 1f, 0.08f), new Color(1f, 1f, 1f, 0.18f), Color.FromHtml("#f5f5f4"));
        btnResume.Pressed += () => SetPauseMenuVisible(false);
        vbox.AddChild(btnResume);

        var btnRestart = MakeMenuButton("↻  Reiniciar Partida", new Color(0.98f, 0.75f, 0.14f, 0.18f), new Color(0.99f, 0.83f, 0.30f, 0.45f), Color.FromHtml("#fde68a"));
        btnRestart.Pressed += () =>
        {
            SetPauseMenuVisible(false);
            ResetRequested?.Invoke();
        };
        vbox.AddChild(btnRestart);

        var btnSettings = MakeMenuButton("⚙  Configurações", new Color(0.38f, 0.65f, 0.98f, 0.18f), new Color(0.58f, 0.77f, 0.99f, 0.45f), Color.FromHtml("#e0f2fe"));
        btnSettings.Pressed += OpenSettingsView;
        vbox.AddChild(btnSettings);

        var btnQuit = MakeMenuButton("✕  Sair do Jogo", new Color(0.96f, 0.25f, 0.37f, 0.22f), new Color(0.98f, 0.44f, 0.52f, 0.50f), Color.FromHtml("#fecdd3"));
        btnQuit.Pressed += () => QuitRequested?.Invoke();
        vbox.AddChild(btnQuit);
    }

    private void BuildSettingsCard(CenterContainer center)
    {
        _settingsCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(480f, 360f),
            Visible = false
        };
        _settingsCard.AddThemeStyleboxOverride("panel", MakeGlassStyle(24, new Color(0.10f, 0.10f, 0.14f, 0.97f), Color.FromHtml("#fbbf24")));
        center.AddChild(_settingsCard);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_bottom", 22);
        _settingsCard.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 14);
        margin.AddChild(vbox);

        // Header
        var headerRow = new HBoxContainer();
        vbox.AddChild(headerRow);

        var btnBack = MakePillButton("← Voltar", "Voltar ao menu de pausa");
        btnBack.Pressed += ShowPauseHome;
        headerRow.AddChild(btnBack);

        var title = new Label
        {
            Text = "⚙  CONFIGURAÇÕES",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        title.AddThemeFontSizeOverride("font_size", 18);
        title.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        headerRow.AddChild(title);

        headerRow.AddChild(new Control { CustomMinimumSize = new Vector2(72, 0) });

        // Tabs Bar: Tela | Jogo | Áudio
        var tabsRow = new HBoxContainer();
        tabsRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(tabsRow);

        _tabBtnScreen = MakePillButton("🖥  Tela", "Configurações de janela, FPS e dicas");
        _tabBtnGame = MakePillButton("♟  Jogo", "Dificuldade da Inteligência Artificial");
        _tabBtnAudio = MakePillButton("🔊  Áudio", "Volumes de som ambiente e SFX das peças");
        _tabBtnScreen.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _tabBtnGame.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _tabBtnAudio.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _tabBtnScreen.Pressed += () => SelectSettingsTab(0);
        _tabBtnGame.Pressed += () => SelectSettingsTab(1);
        _tabBtnAudio.Pressed += () => SelectSettingsTab(2);
        tabsRow.AddChild(_tabBtnScreen);
        tabsRow.AddChild(_tabBtnGame);
        tabsRow.AddChild(_tabBtnAudio);

        vbox.AddChild(new HSeparator());

        // --- TAB 0: TELA ---
        var screenBox = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        screenBox.AddThemeConstantOverride("separation", 14);
        _tabContentScreen = screenBox;
        vbox.AddChild(screenBox);

        var modeTitle = new Label { Text = "Modo de Exibição (F11)" };
        modeTitle.AddThemeFontSizeOverride("font_size", 14);
        modeTitle.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        screenBox.AddChild(modeTitle);

        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 8);
        screenBox.AddChild(modeRow);

        _btnModeWindowed = MakePillButton("Janela", "Janela com minimizar, maximizar e fechar respeitando a barra de tarefas");
        _btnModeBorderless = MakePillButton("Sem Bordas", "Tela cheia sem bordas");
        _btnModeFullscreen = MakePillButton("Tela Cheia", "Tela cheia exclusiva com mouse confinado à tela");
        _btnModeWindowed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnModeBorderless.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnModeFullscreen.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnModeWindowed.Pressed += () => DisplayModeChanged?.Invoke(DisplayScreenMode.Windowed);
        _btnModeBorderless.Pressed += () => DisplayModeChanged?.Invoke(DisplayScreenMode.BorderlessFullscreen);
        _btnModeFullscreen.Pressed += () => DisplayModeChanged?.Invoke(DisplayScreenMode.ExclusiveFullscreen);
        modeRow.AddChild(_btnModeWindowed);
        modeRow.AddChild(_btnModeBorderless);
        modeRow.AddChild(_btnModeFullscreen);

        var modeHint = new Label
        {
            Text = "• Tela Cheia: modo exclusivo onde o cursor permanece confinado na tela.\n• Janela: exibe minimizar/maximizar/fechar respeitando a barra de tarefas.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        modeHint.AddThemeFontSizeOverride("font_size", 12);
        modeHint.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
        screenBox.AddChild(modeHint);

        _chkShowFps = new CheckButton
        {
            Text = "Mostrar contador de FPS",
            ButtonPressed = false,
            FocusMode = Control.FocusModeEnum.None
        };
        _chkShowFps.AddThemeFontSizeOverride("font_size", 14);
        _chkShowFps.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        _chkShowFps.Toggled += (pressed) =>
        {
            _fpsPanel.Visible = pressed;
            ShowFpsToggled?.Invoke(pressed);
        };
        screenBox.AddChild(_chkShowFps);

        _chkShowHints = new CheckButton
        {
            Text = "Mostrar barra de dicas (como jogar)",
            ButtonPressed = true,
            FocusMode = Control.FocusModeEnum.None
        };
        _chkShowHints.AddThemeFontSizeOverride("font_size", 14);
        _chkShowHints.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        _chkShowHints.Toggled += (pressed) =>
        {
            _hintPanel.Visible = pressed;
            ShowHintsToggled?.Invoke(pressed);
        };
        screenBox.AddChild(_chkShowHints);

        // --- TAB 1: JOGO ---
        var gameBox = new VBoxContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Visible = false
        };
        gameBox.AddThemeConstantOverride("separation", 14);
        _tabContentGame = gameBox;
        vbox.AddChild(gameBox);

        var diffTitle = new Label { Text = "Dificuldade da Inteligência Artificial" };
        diffTitle.AddThemeFontSizeOverride("font_size", 14);
        diffTitle.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        gameBox.AddChild(diffTitle);

        var diffRow = new HBoxContainer();
        diffRow.AddThemeConstantOverride("separation", 8);
        gameBox.AddChild(diffRow);

        _btnDiffEasy = MakePillButton("Fácil", "Profundidade 1 (Jogo Casual)");
        _btnDiffMedium = MakePillButton("Médio", "Profundidade 3 + Quiescência");
        _btnDiffMaster = MakePillButton("Mestre", "Profundidade 4 + Quiescência + Anti-Repetição");
        _btnDiffEasy.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnDiffMedium.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnDiffMaster.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnDiffEasy.Pressed += () => DifficultyChanged?.Invoke(AiDifficulty.Easy);
        _btnDiffMedium.Pressed += () => DifficultyChanged?.Invoke(AiDifficulty.Medium);
        _btnDiffMaster.Pressed += () => DifficultyChanged?.Invoke(AiDifficulty.Master);
        diffRow.AddChild(_btnDiffEasy);
        diffRow.AddChild(_btnDiffMedium);
        diffRow.AddChild(_btnDiffMaster);

        _diffDescriptionLabel = new Label
        {
            Text = "Médio: Profundidade 3 + Quiescência, Livro de Aberturas e Tabelas Posicionais.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _diffDescriptionLabel.AddThemeFontSizeOverride("font_size", 13);
        _diffDescriptionLabel.AddThemeColorOverride("font_color", Color.FromHtml("#d6d3d1"));
        gameBox.AddChild(_diffDescriptionLabel);

        // --- TAB 2: ÁUDIO ---
        var audioBox = new VBoxContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Visible = false
        };
        audioBox.AddThemeConstantOverride("separation", 16);
        _tabContentAudio = audioBox;
        vbox.AddChild(audioBox);

        (_sliderMaster, _lblMasterPct) = AddVolumeSliderRow(audioBox, "Volume Geral", 100f,
            v => MasterVolumeChanged?.Invoke(v / 100f));
        (_sliderAmbient, _lblAmbientPct) = AddVolumeSliderRow(audioBox, "Som Ambiente (Catedral)", 65f,
            v => AmbientVolumeChanged?.Invoke(v / 100f));
        (_sliderSfx, _lblSfxPct) = AddVolumeSliderRow(audioBox, "SFX (Movimento das Peças)", 90f,
            v => SfxVolumeChanged?.Invoke(v / 100f));

        SelectSettingsTab(0);
    }

    private static (HSlider Slider, Label PctLabel) AddVolumeSliderRow(
        VBoxContainer parent, string labelText, float initialPct, Action<float> onChanged)
    {
        var rowCol = new VBoxContainer();
        rowCol.AddThemeConstantOverride("separation", 4);
        parent.AddChild(rowCol);

        var topRow = new HBoxContainer();
        rowCol.AddChild(topRow);

        var lbl = new Label { Text = labelText, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        lbl.AddThemeFontSizeOverride("font_size", 14);
        lbl.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        topRow.AddChild(lbl);

        var pctLbl = new Label { Text = $"{(int)initialPct}%" };
        pctLbl.AddThemeFontSizeOverride("font_size", 13);
        pctLbl.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        topRow.AddChild(pctLbl);

        var slider = new HSlider
        {
            MinValue = 0,
            MaxValue = 100,
            Step = 1,
            Value = initialPct,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.None
        };
        slider.ValueChanged += (val) =>
        {
            pctLbl.Text = $"{(int)val}%";
            onChanged((float)val);
        };
        rowCol.AddChild(slider);

        return (slider, pctLbl);
    }

    private void SelectSettingsTab(int index)
    {
        _tabContentScreen.Visible = index == 0;
        _tabContentGame.Visible = index == 1;
        _tabContentAudio.Visible = index == 2;
        StyleActiveButton(_tabBtnScreen, index == 0, false);
        StyleActiveButton(_tabBtnGame, index == 1, false);
        StyleActiveButton(_tabBtnAudio, index == 2, false);
    }

    private void OpenSettingsView()
    {
        _pauseMenuCard.Visible = false;
        _settingsCard.Visible = true;
    }

    private void ShowPauseHome()
    {
        _settingsCard.Visible = false;
        _pauseMenuCard.Visible = true;
    }

    public void HandleEscapePressed()
    {
        if (!IsPauseMenuOpen)
        {
            ShowPauseHome();
            SetPauseMenuVisible(true);
        }
        else if (_settingsCard.Visible)
        {
            ShowPauseHome();
        }
        else
        {
            SetPauseMenuVisible(false);
        }
    }

    public void SetPauseMenuVisible(bool visible)
    {
        if (_escOverlay == null) return;
        _escOverlay.Visible = visible;
        if (visible) ShowPauseHome();
    }

    public void SetDisplayModeHighlight(DisplayScreenMode mode)
    {
        if (_btnModeWindowed == null) return;
        StyleActiveButton(_btnModeWindowed, mode == DisplayScreenMode.Windowed, false);
        StyleActiveButton(_btnModeBorderless, mode == DisplayScreenMode.BorderlessFullscreen, false);
        StyleActiveButton(_btnModeFullscreen, mode == DisplayScreenMode.ExclusiveFullscreen, false);
    }

    public void SetDisplayToggles(bool showFps, bool showHints)
    {
        if (_chkShowFps != null)
        {
            _chkShowFps.SetPressedNoSignal(showFps);
            _fpsPanel.Visible = showFps;
        }
        if (_chkShowHints != null)
        {
            _chkShowHints.SetPressedNoSignal(showHints);
            _hintPanel.Visible = showHints;
        }
    }

    public void SetAudioSliders(float master, float ambient, float sfx)
    {
        if (_sliderMaster == null) return;
        _sliderMaster.SetValueNoSignal(MathF.Round(master * 100f));
        _lblMasterPct.Text = $"{(int)MathF.Round(master * 100f)}%";
        _sliderAmbient.SetValueNoSignal(MathF.Round(ambient * 100f));
        _lblAmbientPct.Text = $"{(int)MathF.Round(ambient * 100f)}%";
        _sliderSfx.SetValueNoSignal(MathF.Round(sfx * 100f));
        _lblSfxPct.Text = $"{(int)MathF.Round(sfx * 100f)}%";
    }

    private void ToggleLogPanel()
    {
        _logPanelVisible = !_logPanelVisible;
        _moveLogPanel.Visible = _logPanelVisible;
        if (!_logPanelVisible) MoveLogHoverExited?.Invoke();
    }

    private void ToggleLogCollapse()
    {
        _logCollapsed = !_logCollapsed;
        _logColumnsHeader.Visible = !_logCollapsed;
        _moveLogScroll.Visible = !_logCollapsed;
        _btnLogCollapse.Text = _logCollapsed ? "▼" : "▲";
        if (_logCollapsed)
        {
            _moveLogPanel.AnchorBottom = 0f;
            _moveLogPanel.OffsetBottom = 185f;
        }
        else
        {
            _moveLogPanel.AnchorBottom = 1f;
            _moveLogPanel.OffsetBottom = -62f;
        }
    }

    public void ShowToast(string message)
    {
        _toastLabel.Text = message;
        _toastPanel.Visible = true;
        _toastPanel.Modulate = Colors.White;
        _toastTimer = 3.2f;
    }

    public void SetCameraLabel(string presetName)
    {
        _btnCamera.Text = $"🎥 {presetName}";
    }

    public void SetSoundEnabled(bool enabled)
    {
        _btnSound.Text = enabled ? "🔊" : "🔇";
    }

    public void UpdateStatus(
        ChessBoard board,
        bool whiteIsAi,
        bool blackIsAi,
        AiDifficulty difficulty,
        AiTelemetry telemetry,
        int capturedWhiteCount,
        int capturedBlackCount,
        bool canUndo,
        bool isAiTurn)
    {
        _capturedByWhiteLabel.Text = $"⚪ {capturedWhiteCount}";
        _capturedByBlackLabel.Text = $"🟣 {capturedBlackCount}";

        bool hasAnyAi = whiteIsAi || blackIsAi;
        _telemetryLabel.Visible = hasAnyAi;
        if (hasAnyAi)
        {
            double pawnEval = telemetry.Score / 100.0;
            string signedEval = telemetry.Score > 0 ? $"+{pawnEval:0.0}" : $"{pawnEval:0.0}";
            _telemetryLabel.Text = $"IA: d={telemetry.Depth} • {telemetry.Nodes} nós • {signedEval}";
        }

        _btnCtrlWhite.Text = whiteIsAi ? "⚪ IA" : "⚪ Você";
        _btnCtrlBlack.Text = blackIsAi ? "🟣 IA" : "🟣 Você";
        StyleActiveButton(_btnCtrlWhite, !whiteIsAi, whiteIsAi);
        StyleActiveButton(_btnCtrlBlack, !blackIsAi, blackIsAi);

        StyleActiveButton(_btnDiffEasy, difficulty == AiDifficulty.Easy, false);
        StyleActiveButton(_btnDiffMedium, difficulty == AiDifficulty.Medium, false);
        StyleActiveButton(_btnDiffMaster, difficulty == AiDifficulty.Master, false);
        _diffDescriptionLabel.Text = difficulty switch
        {
            AiDifficulty.Easy => "Fácil: Profundidade 1 com ruído estocástico (ideal para partidas casuais).",
            AiDifficulty.Medium => "Médio: Profundidade 3 + Quiescência, Livro de Aberturas e Tabelas Posicionais.",
            _ => "Mestre: Profundidade 4 + Quiescência determinística, Killer Moves e Anti-Repetição."
        };

        _btnUndo.Disabled = !canUndo;
        _btnUndo.Modulate = canUndo ? Colors.White : new Color(1f, 1f, 1f, 0.4f);

        if (!whiteIsAi && !blackIsAi)
        {
            _playerSideLabel.Text = "2 Jogadores";
            _playerSideDot.Color = Color.FromHtml("#fbbf24");
        }
        else if (whiteIsAi && blackIsAi)
        {
            _playerSideLabel.Text = "IA vs IA";
            _playerSideDot.Color = Color.FromHtml("#38bdf8");
        }
        else if (!whiteIsAi)
        {
            _playerSideLabel.Text = "Você: Mármore";
            _playerSideDot.Color = Color.FromHtml("#f5f5f4");
        }
        else
        {
            _playerSideLabel.Text = "Você: Obsidiana";
            _playerSideDot.Color = Color.FromHtml("#a855f7");
        }

        if (board.IsCheckmate())
        {
            string winner = board.Turn == PieceColor.White ? "Obsidiana (Pretas)" : "Mármore (Brancas)";
            _statusLabel.Text = $"Xeque-mate • {winner} venceu!";
            _turnDot.Color = Color.FromHtml("#fbbf24");
        }
        else if (board.IsDraw())
        {
            _statusLabel.Text = "Empate • Afogamento / Repetição";
            _turnDot.Color = Color.FromHtml("#38bdf8");
        }
        else
        {
            string checkTag = board.IsInCheck() ? " (XEQUE!)" : "";
            string roleTag = isAiTurn ? " (IA Pensando...)" : " (Sua Vez)";
            if (board.Turn == PieceColor.White)
            {
                _statusLabel.Text = $"Vez do Mármore{roleTag}{checkTag}";
                _turnDot.Color = Color.FromHtml("#f5f5f4");
            }
            else
            {
                _statusLabel.Text = $"Vez da Obsidiana{roleTag}{checkTag}";
                _turnDot.Color = Color.FromHtml("#a855f7");
            }
        }
    }

    public void RenderMoveLog(IReadOnlyList<MoveLogEntry> moveLog, GamePhase phase)
    {
        _btnLogToggle.Text = $"📜 Lances ({moveLog.Count})";
        _gamePhaseBadge.Text = phase switch
        {
            GamePhase.Opening => "Abertura",
            GamePhase.Middlegame => "Meio-Jogo",
            _ => "Final"
        };

        // Fast incremental append when exactly 1 new move was added
        if (moveLog.Count > 0 && moveLog.Count == _renderedMoveCount + 1)
        {
            if (_renderedMoveCount == 0)
            {
                foreach (Node child in _moveLogBody.GetChildren()) child.QueueFree();
            }
            AppendMoveCell(moveLog[^1]);
            _renderedMoveCount = moveLog.Count;
            UpdateMoveLogFooter(moveLog[^1]);
            CallDeferred(nameof(ScrollLogToBottom));
            return;
        }

        // Full rebuild (Reset / Undo / initial load)
        foreach (Node child in _moveLogBody.GetChildren()) child.QueueFree();
        _renderedMoveCount = 0;
        _lastTurnRow = null;
        _lastRowPlaceholder = null;
        _lastLatestButton = null;

        if (moveLog.Count == 0)
        {
            var empty = new Label
            {
                Text = "Nenhum movimento registrado ainda.",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            empty.AddThemeFontSizeOverride("font_size", 13);
            empty.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
            _moveLogBody.AddChild(empty);
            _lastMoveSummary.Text = "Aguardando abertura...";
            return;
        }

        for (int i = 0; i < moveLog.Count; i++)
        {
            AppendMoveCell(moveLog[i]);
        }
        _renderedMoveCount = moveLog.Count;
        UpdateMoveLogFooter(moveLog[^1]);
        CallDeferred(nameof(ScrollLogToBottom));
    }

    private void AppendMoveCell(MoveLogEntry entry)
    {
        if (_lastLatestButton != null && IsInstanceValid(_lastLatestButton))
        {
            StyleMoveButton(_lastLatestButton, isLatest: false);
        }

        Button newBtn = CreateMoveCell(entry, isLatest: true);
        _lastLatestButton = newBtn;

        if (entry.Color == PieceColor.White || _lastTurnRow == null)
        {
            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 5);
            _moveLogBody.AddChild(row);

            var numLbl = new Label { Text = $"{entry.TurnNumber}.", CustomMinimumSize = new Vector2(30, 0) };
            numLbl.AddThemeFontSizeOverride("font_size", 12);
            numLbl.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
            row.AddChild(numLbl);

            row.AddChild(newBtn);

            var placeholder = new Label { Text = "...", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            placeholder.AddThemeFontSizeOverride("font_size", 12);
            placeholder.AddThemeColorOverride("font_color", Color.FromHtml("#57534e"));
            row.AddChild(placeholder);

            _lastTurnRow = row;
            _lastRowPlaceholder = placeholder;
        }
        else
        {
            if (_lastRowPlaceholder != null && IsInstanceValid(_lastRowPlaceholder))
            {
                _lastRowPlaceholder.QueueFree();
                _lastRowPlaceholder = null;
            }
            _lastTurnRow.AddChild(newBtn);
            _lastTurnRow = null;
        }
    }

    private void UpdateMoveLogFooter(MoveLogEntry last)
    {
        string sideName = last.Color == PieceColor.White ? "Mármore" : "Obsidiana";
        string sep = last.Color == PieceColor.White ? "." : "...";
        _lastMoveSummary.Text = $"Último: {last.TurnNumber}{sep} {last.SanPt} ({last.From}→{last.To}) • {sideName}";
    }

    private void ScrollLogToBottom()
    {
        if (_moveLogScroll != null)
        {
            _moveLogScroll.ScrollVertical = (int)_moveLogScroll.GetVScrollBar().MaxValue;
        }
    }

    private Button CreateMoveCell(MoveLogEntry entry, bool isLatest)
    {
        string badge = entry.IsCheckmate ? " #" : (entry.IsCheck ? " +" : (entry.IsCapture ? " ⚔" : ""));
        var btn = new Button
        {
            Text = $"{entry.Icon}{entry.SanPt}{badge}  {entry.From}→{entry.To}",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 30f),
            Alignment = HorizontalAlignment.Left,
            FocusMode = Control.FocusModeEnum.None,
            ClipText = true
        };
        btn.AddThemeFontSizeOverride("font_size", 12);
        StyleMoveButton(btn, isLatest);

        string fromSq = entry.From;
        string toSq = entry.To;
        btn.MouseEntered += () => MoveLogHovered?.Invoke(fromSq, toSq);
        btn.MouseExited += () => MoveLogHoverExited?.Invoke();
        btn.Pressed += () => MoveLogClicked?.Invoke(fromSq, toSq);
        return btn;
    }

    private static void StyleMoveButton(Button btn, bool isLatest)
    {
        var style = MakeGlassStyle(8, isLatest ? new Color(0.98f, 0.75f, 0.14f, 0.22f) : new Color(1f, 1f, 1f, 0.06f),
            isLatest ? Color.FromHtml("#fcd34d") : new Color(1f, 1f, 1f, 0.08f));
        btn.AddThemeStyleboxOverride("normal", style);
        btn.AddThemeStyleboxOverride("hover", MakeGlassStyle(8, new Color(1f, 1f, 1f, 0.15f)));
        btn.AddThemeColorOverride("font_color", isLatest ? Color.FromHtml("#fef3c7") : Color.FromHtml("#e7e5e4"));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_toastTimer > 0f)
        {
            _toastTimer -= dt;
            if (_toastTimer <= 0f)
            {
                _toastPanel.Visible = false;
            }
            else if (_toastTimer < 0.4f)
            {
                _toastPanel.Modulate = new Color(1f, 1f, 1f, _toastTimer / 0.4f);
            }
        }

        if (_pgnResetTimer > 0f)
        {
            _pgnResetTimer -= dt;
            if (_pgnResetTimer <= 0f) _btnCopyPgn.Text = "📋 PGN";
        }

        if (_gameOverCopyResetTimer > 0f)
        {
            _gameOverCopyResetTimer -= dt;
            if (_gameOverCopyResetTimer <= 0f && _btnGameOverCopyPgn != null)
                _btnGameOverCopyPgn.Text = "📋  Copiar PGN";
        }

        if (_fpsPanel != null && _fpsPanel.Visible)
        {
            _fpsAccum += dt;
            if (_fpsAccum >= 0.25f)
            {
                _fpsAccum = 0f;
                _fpsLabel.Text = $"{Engine.GetFramesPerSecond():0} FPS";
            }
        }
    }

    private static Button MakeMenuButton(string text, Color bg, Color border, Color textColor)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0f, 44f),
            FocusMode = Control.FocusModeEnum.None
        };
        btn.AddThemeFontSizeOverride("font_size", 15);
        btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(14, bg, border));
        btn.AddThemeStyleboxOverride("hover", MakeGlassStyle(14, bg.Lightened(0.15f), border));
        btn.AddThemeStyleboxOverride("pressed", MakeGlassStyle(14, bg.Lightened(0.25f), border));
        btn.AddThemeColorOverride("font_color", textColor);
        return btn;
    }

    private static Button MakePillButton(string text, string tooltip, bool accentAmber = false)
    {
        var btn = new Button
        {
            Text = text,
            TooltipText = tooltip,
            FocusMode = Control.FocusModeEnum.None
        };
        btn.AddThemeFontSizeOverride("font_size", 13);
        Color bg = accentAmber ? new Color(0.98f, 0.75f, 0.14f, 0.22f) : new Color(1f, 1f, 1f, 0.07f);
        Color border = accentAmber ? new Color(0.99f, 0.83f, 0.30f, 0.45f) : new Color(1f, 1f, 1f, 0.15f);
        btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(16, bg, border));
        btn.AddThemeStyleboxOverride("hover", MakeGlassStyle(16, new Color(1f, 1f, 1f, 0.16f), border));
        btn.AddThemeStyleboxOverride("pressed", MakeGlassStyle(16, new Color(1f, 1f, 1f, 0.22f), border));
        btn.AddThemeStyleboxOverride("disabled", MakeGlassStyle(16, new Color(bg.R, bg.G, bg.B, bg.A * 0.55f), new Color(border.R, border.G, border.B, border.A * 0.55f)));
        btn.AddThemeColorOverride("font_color", accentAmber ? Color.FromHtml("#fde68a") : Color.FromHtml("#f5f5f4"));
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.95f, 0.95f, 0.94f, 0.55f));
        return btn;
    }

    private static void StyleActiveButton(Button btn, bool activeAmber, bool activePurple)
    {
        if (activeAmber)
        {
            var st = MakeGlassStyle(16, new Color(0.98f, 0.75f, 0.14f, 0.24f), new Color(0.99f, 0.83f, 0.30f, 0.50f));
            btn.AddThemeStyleboxOverride("normal", st);
            btn.AddThemeStyleboxOverride("disabled", st);
            btn.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        }
        else if (activePurple)
        {
            var st = MakeGlassStyle(16, new Color(0.66f, 0.33f, 0.97f, 0.22f), new Color(0.75f, 0.52f, 0.99f, 0.45f));
            btn.AddThemeStyleboxOverride("normal", st);
            btn.AddThemeStyleboxOverride("disabled", st);
            btn.AddThemeColorOverride("font_color", Color.FromHtml("#e9d5ff"));
        }
        else
        {
            var st = MakeGlassStyle(16, new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0.15f));
            btn.AddThemeStyleboxOverride("normal", st);
            btn.AddThemeStyleboxOverride("disabled", st);
            btn.AddThemeColorOverride("font_color", Color.FromHtml("#e7e5e4"));
        }
    }

    private static StyleBoxFlat MakeGlassStyle(int radius, Color bg, Color? border = null)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border ?? new Color(1f, 1f, 1f, 0.15f),
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };
    }
}
