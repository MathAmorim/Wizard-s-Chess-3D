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
    public event Action? CopyPgnRequested;
    public event Action<string, string>? MoveLogHovered;
    public event Action? MoveLogHoverExited;
    public event Action<string, string>? MoveLogClicked;

    private Label _playerSideLabel = null!;
    private ColorRect _playerSideDot = null!;
    private ColorRect _turnDot = null!;
    private Label _statusLabel = null!;
    private Label _capturedByWhiteLabel = null!;
    private Label _capturedByBlackLabel = null!;
    private Label _telemetryLabel = null!;

    private Button _btnCtrlWhite = null!;
    private Button _btnCtrlBlack = null!;
    private HBoxContainer _difficultyGroup = null!;
    private Button _btnDiffEasy = null!;
    private Button _btnDiffMedium = null!;
    private Button _btnDiffMaster = null!;
    private Button _btnUndo = null!;
    private Button _btnLogToggle = null!;
    private Button _btnCamera = null!;
    private Button _btnSound = null!;
    private Button _btnReset = null!;

    // Move Log Card
    private PanelContainer _moveLogPanel = null!;
    private Button _btnCopyPgn = null!;
    private Button _btnLogCollapse = null!;
    private HBoxContainer _logColumnsHeader = null!;
    private ScrollContainer _moveLogScroll = null!;
    private VBoxContainer _moveLogBody = null!;
    private Label _lastMoveSummary = null!;
    private Label _gamePhaseBadge = null!;

    // Toast
    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private float _toastTimer;
    private float _pgnResetTimer;

    // ESC Pause Menu
    private Control _escMenuOverlay = null!;
    private Button _btnModeWindowed = null!;
    private Button _btnModeBorderless = null!;
    private Button _btnModeFullscreen = null!;
    public bool IsPauseMenuOpen => _escMenuOverlay != null && _escMenuOverlay.Visible;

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
        BuildMoveLogCard(root);
        BuildToast(root);
        BuildBottomHint(root);
        BuildEscMenu(root);
    }

    private void BuildTopBar(Control root)
    {
        var topBar = new PanelContainer { Name = "TopBar" };
        topBar.AddThemeStyleboxOverride("panel", MakeGlassStyle(26, new Color(0.094f, 0.094f, 0.125f, 0.82f)));
        topBar.AnchorLeft = 0.02f;
        topBar.AnchorRight = 0.98f;
        topBar.AnchorTop = 0f;
        topBar.AnchorBottom = 0f;
        topBar.OffsetTop = 14f;
        topBar.OffsetBottom = 74f;
        root.AddChild(topBar);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 18);
        margin.AddThemeConstantOverride("margin_right", 18);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        topBar.AddChild(margin);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        margin.AddChild(row);

        // Left: Brand + Side + Turn status
        var leftBox = new HBoxContainer();
        leftBox.AddThemeConstantOverride("separation", 10);
        row.AddChild(leftBox);

        var brandIcon = new Label
        {
            Text = "♜",
            VerticalAlignment = VerticalAlignment.Center
        };
        brandIcon.AddThemeFontSizeOverride("font_size", 24);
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
        sideBadge.AddThemeStyleboxOverride("panel", MakeGlassStyle(12, new Color(1f, 1f, 1f, 0.07f)));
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

        _playerSideDot = new ColorRect { CustomMinimumSize = new Vector2(9, 9), Color = Colors.White };
        sideBadgeRow.AddChild(_playerSideDot);
        _playerSideLabel = new Label { Text = "Você: Mármore" };
        _playerSideLabel.AddThemeFontSizeOverride("font_size", 11);
        _playerSideLabel.AddThemeColorOverride("font_color", Color.FromHtml("#d6d3d1"));
        sideBadgeRow.AddChild(_playerSideLabel);

        var statusRow = new HBoxContainer();
        statusRow.AddThemeConstantOverride("separation", 6);
        titleCol.AddChild(statusRow);

        _turnDot = new ColorRect { CustomMinimumSize = new Vector2(10, 10), Color = Colors.White };
        statusRow.AddChild(_turnDot);
        _statusLabel = new Label { Text = "Vez do Mármore (Sua Vez)" };
        _statusLabel.AddThemeFontSizeOverride("font_size", 12);
        _statusLabel.AddThemeColorOverride("font_color", Color.FromHtml("#d6d3d1"));
        statusRow.AddChild(_statusLabel);

        // Center: Shattered Tally & Telemetry
        var centerSpacer1 = new Control { SizeFlagsHorizontal = Control.SizeFlags.Expand };
        row.AddChild(centerSpacer1);

        var telemetryPill = new PanelContainer();
        telemetryPill.AddThemeStyleboxOverride("panel", MakeGlassStyle(16, new Color(0f, 0f, 0f, 0.35f)));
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
        _capturedByWhiteLabel.AddThemeFontSizeOverride("font_size", 12);
        _capturedByWhiteLabel.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        _capturedByWhiteLabel.TooltipText = "Peças de Obsidiana despedaçadas pelas Brancas";
        teleRow.AddChild(_capturedByWhiteLabel);

        _capturedByBlackLabel = new Label { Text = "🟣 0" };
        _capturedByBlackLabel.AddThemeFontSizeOverride("font_size", 12);
        _capturedByBlackLabel.AddThemeColorOverride("font_color", Color.FromHtml("#d8b4fe"));
        _capturedByBlackLabel.TooltipText = "Peças de Mármore despedaçadas pelas Pretas";
        teleRow.AddChild(_capturedByBlackLabel);

        _telemetryLabel = new Label { Text = "IA: d=3+Q • 0 nós • 0.0" };
        _telemetryLabel.AddThemeFontSizeOverride("font_size", 11);
        _telemetryLabel.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        teleRow.AddChild(_telemetryLabel);

        var centerSpacer2 = new Control { SizeFlagsHorizontal = Control.SizeFlags.Expand };
        row.AddChild(centerSpacer2);

        // Right: Side Controllers, Difficulty, Undo, Log, Camera, Sound, Reset
        var controlsRow = new HBoxContainer();
        controlsRow.AddThemeConstantOverride("separation", 6);
        row.AddChild(controlsRow);

        // Side controllers pill
        _btnCtrlWhite = MakePillButton("⚪ Você", "Alternar controle das Brancas (Mármore) entre Você e IA");
        _btnCtrlWhite.Pressed += () => SideControllerToggled?.Invoke(PieceColor.White);
        controlsRow.AddChild(_btnCtrlWhite);

        var vsLbl = new Label { Text = "vs", VerticalAlignment = VerticalAlignment.Center };
        vsLbl.AddThemeFontSizeOverride("font_size", 11);
        vsLbl.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.35f));
        controlsRow.AddChild(vsLbl);

        _btnCtrlBlack = MakePillButton("🟣 IA", "Alternar controle das Pretas (Obsidiana) entre Você e IA");
        _btnCtrlBlack.Pressed += () => SideControllerToggled?.Invoke(PieceColor.Black);
        controlsRow.AddChild(_btnCtrlBlack);

        // Difficulty group
        _difficultyGroup = new HBoxContainer();
        _difficultyGroup.AddThemeConstantOverride("separation", 3);
        controlsRow.AddChild(_difficultyGroup);

        _btnDiffEasy = MakePillButton("Fácil", "Profundidade 1 (Jogo Casual)");
        _btnDiffMedium = MakePillButton("Médio", "Profundidade 3 + Quiescência (Negamax Alfa-Beta)");
        _btnDiffMaster = MakePillButton("Mestre", "Profundidade 4 + Quiescência + Anti-Repetição");
        _btnDiffEasy.Pressed += () => DifficultyChanged?.Invoke(AiDifficulty.Easy);
        _btnDiffMedium.Pressed += () => DifficultyChanged?.Invoke(AiDifficulty.Medium);
        _btnDiffMaster.Pressed += () => DifficultyChanged?.Invoke(AiDifficulty.Master);
        _difficultyGroup.AddChild(_btnDiffEasy);
        _difficultyGroup.AddChild(_btnDiffMedium);
        _difficultyGroup.AddChild(_btnDiffMaster);

        _btnUndo = MakePillButton("↶ Voltar", "Voltar lance (Ctrl+Z)");
        _btnUndo.Pressed += () => UndoRequested?.Invoke();
        controlsRow.AddChild(_btnUndo);

        _btnLogToggle = MakePillButton("📜 Lances (0)", "Mostrar / Ocultar Histórico de Lances");
        _btnLogToggle.Pressed += ToggleLogPanel;
        controlsRow.AddChild(_btnLogToggle);

        _btnCamera = MakePillButton("🎥 Cathedral", "Alternar ângulo da câmera");
        _btnCamera.Pressed += () => CameraCycleRequested?.Invoke();
        controlsRow.AddChild(_btnCamera);

        _btnSound = MakePillButton("🔊", "Ativar / Silenciar áudio de catedral");
        _btnSound.Pressed += () => SoundToggled?.Invoke();
        controlsRow.AddChild(_btnSound);

        _btnReset = MakePillButton("↻ Reset", "Reiniciar partida e reconstruir peças", accentAmber: true);
        _btnReset.Pressed += () => ResetRequested?.Invoke();
        controlsRow.AddChild(_btnReset);
    }

    private void BuildMoveLogCard(Control root)
    {
        _moveLogPanel = new PanelContainer { Name = "MoveLogPanel" };
        _moveLogPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(20, new Color(0.094f, 0.094f, 0.125f, 0.84f)));
        _moveLogPanel.AnchorLeft = 1f;
        _moveLogPanel.AnchorRight = 1f;
        _moveLogPanel.AnchorTop = 0f;
        _moveLogPanel.AnchorBottom = 0f;
        _moveLogPanel.OffsetLeft = -345f;
        _moveLogPanel.OffsetRight = -22f;
        _moveLogPanel.OffsetTop = 92f;
        _moveLogPanel.OffsetBottom = 640f;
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
        headerMargin.AddThemeConstantOverride("margin_bottom", 10);
        cardVBox.AddChild(headerMargin);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 6);
        headerMargin.AddChild(headerRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hTitle = new Label { Text = "HISTÓRICO DE LANCES" };
        hTitle.AddThemeFontSizeOverride("font_size", 13);
        hTitle.AddThemeColorOverride("font_color", Color.FromHtml("#f5f5f4"));
        titleCol.AddChild(hTitle);

        var hSub = new Label { Text = "Passe o mouse para destacar no 3D" };
        hSub.AddThemeFontSizeOverride("font_size", 10);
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

        var cNum = new Label { Text = "#", CustomMinimumSize = new Vector2(36, 0) };
        var cWhite = new Label { Text = "⚪ MÁRMORE", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var cBlack = new Label { Text = "🟣 OBSIDIANA", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (Label l in new[] { cNum, cWhite, cBlack })
        {
            l.AddThemeFontSizeOverride("font_size", 10);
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
        _moveLogBody.AddThemeConstantOverride("separation", 4);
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
        _lastMoveSummary.AddThemeFontSizeOverride("font_size", 11);
        _lastMoveSummary.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        footerRow.AddChild(_lastMoveSummary);

        _gamePhaseBadge = new Label { Text = "Abertura" };
        _gamePhaseBadge.AddThemeFontSizeOverride("font_size", 10);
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
        _toastPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(20, new Color(0.12f, 0.11f, 0.16f, 0.92f), Color.FromHtml("#fbbf24")));
        _toastPanel.AnchorLeft = 0.5f;
        _toastPanel.AnchorRight = 0.5f;
        _toastPanel.AnchorTop = 0f;
        _toastPanel.AnchorBottom = 0f;
        _toastPanel.OffsetLeft = -240f;
        _toastPanel.OffsetRight = 240f;
        _toastPanel.OffsetTop = 90f;
        _toastPanel.OffsetBottom = 128f;
        root.AddChild(_toastPanel);

        _toastLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _toastLabel.AddThemeFontSizeOverride("font_size", 13);
        _toastLabel.AddThemeColorOverride("font_color", Color.FromHtml("#fef3c7"));
        _toastPanel.AddChild(_toastLabel);
    }

    private void BuildBottomHint(Control root)
    {
        var hintPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        hintPanel.AddThemeStyleboxOverride("panel", MakeGlassStyle(18, new Color(0.094f, 0.094f, 0.125f, 0.72f)));
        hintPanel.AnchorLeft = 0.5f;
        hintPanel.AnchorRight = 0.5f;
        hintPanel.AnchorTop = 1f;
        hintPanel.AnchorBottom = 1f;
        hintPanel.OffsetLeft = -330f;
        hintPanel.OffsetRight = 330f;
        hintPanel.OffsetTop = -44f;
        hintPanel.OffsetBottom = -14f;
        root.AddChild(hintPanel);

        var hintLbl = new Label
        {
            Text = "Arraste ou clique nas peças  •  Arraste fora para girar câmera  •  Scroll: Zoom  •  Ctrl+Z: Voltar  •  ESC: Menu",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        hintLbl.AddThemeFontSizeOverride("font_size", 11);
        hintLbl.AddThemeColorOverride("font_color", Color.FromHtml("#d6d3d1"));
        hintPanel.AddChild(hintLbl);
    }

    private void BuildEscMenu(Control root)
    {
        _escMenuOverlay = new ColorRect
        {
            Name = "EscMenuOverlay",
            Color = new Color(0.03f, 0.03f, 0.06f, 0.68f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _escMenuOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_escMenuOverlay);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _escMenuOverlay.AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(370f, 0f)
        };
        card.AddThemeStyleboxOverride("panel", MakeGlassStyle(24, new Color(0.10f, 0.10f, 0.14f, 0.96f), Color.FromHtml("#fbbf24")));
        center.AddChild(card);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 22);
        margin.AddThemeConstantOverride("margin_bottom", 22);
        card.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        margin.AddChild(vbox);

        var title = new Label
        {
            Text = "♜  WIZARD'S CHESS",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 18);
        title.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        vbox.AddChild(title);

        var subtitle = new Label
        {
            Text = "Menu de Pausa",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        subtitle.AddThemeFontSizeOverride("font_size", 12);
        subtitle.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
        vbox.AddChild(subtitle);

        vbox.AddChild(new HSeparator());

        var modeLbl = new Label
        {
            Text = "Modo de Exibição (F11)",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        modeLbl.AddThemeFontSizeOverride("font_size", 11);
        modeLbl.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
        vbox.AddChild(modeLbl);

        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(modeRow);

        _btnModeWindowed = MakePillButton("Janela", "Modo janela com minimizar, maximizar e fechar");
        _btnModeWindowed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnModeWindowed.Pressed += () => DisplayModeChanged?.Invoke(DisplayScreenMode.Windowed);
        modeRow.AddChild(_btnModeWindowed);

        _btnModeBorderless = MakePillButton("Sem Bordas", "Tela cheia sem bordas");
        _btnModeBorderless.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnModeBorderless.Pressed += () => DisplayModeChanged?.Invoke(DisplayScreenMode.BorderlessFullscreen);
        modeRow.AddChild(_btnModeBorderless);

        _btnModeFullscreen = MakePillButton("Tela Cheia", "Tela cheia exclusiva");
        _btnModeFullscreen.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _btnModeFullscreen.Pressed += () => DisplayModeChanged?.Invoke(DisplayScreenMode.ExclusiveFullscreen);
        modeRow.AddChild(_btnModeFullscreen);

        vbox.AddChild(new HSeparator());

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

        var btnQuit = MakeMenuButton("✕  Sair do Jogo", new Color(0.96f, 0.25f, 0.37f, 0.22f), new Color(0.98f, 0.44f, 0.52f, 0.50f), Color.FromHtml("#fecdd3"));
        btnQuit.Pressed += () => QuitRequested?.Invoke();
        vbox.AddChild(btnQuit);
    }

    private static Button MakeMenuButton(string text, Color bg, Color border, Color textColor)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0f, 40f),
            FocusMode = Control.FocusModeEnum.None
        };
        btn.AddThemeFontSizeOverride("font_size", 14);
        btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(14, bg, border));
        btn.AddThemeStyleboxOverride("hover", MakeGlassStyle(14, bg.Lightened(0.15f), border));
        btn.AddThemeStyleboxOverride("pressed", MakeGlassStyle(14, bg.Lightened(0.25f), border));
        btn.AddThemeColorOverride("font_color", textColor);
        return btn;
    }

    public void TogglePauseMenu() => SetPauseMenuVisible(!IsPauseMenuOpen);

    public void SetPauseMenuVisible(bool visible)
    {
        if (_escMenuOverlay != null) _escMenuOverlay.Visible = visible;
    }

    public void SetDisplayModeHighlight(DisplayScreenMode mode)
    {
        if (_btnModeWindowed == null) return;
        StyleActiveButton(_btnModeWindowed, mode == DisplayScreenMode.Windowed, false);
        StyleActiveButton(_btnModeBorderless, mode == DisplayScreenMode.BorderlessFullscreen, false);
        StyleActiveButton(_btnModeFullscreen, mode == DisplayScreenMode.ExclusiveFullscreen, false);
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
        _moveLogPanel.OffsetBottom = _logCollapsed ? 185f : 640f;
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

        double pawnEval = telemetry.Score / 100.0;
        string signedEval = telemetry.Score > 0 ? $"+{pawnEval:0.0}" : $"{pawnEval:0.0}";
        _telemetryLabel.Text = $"IA: d={telemetry.Depth} • {telemetry.Nodes} nós • {signedEval}";

        _btnCtrlWhite.Text = whiteIsAi ? "⚪ IA" : "⚪ Você";
        _btnCtrlBlack.Text = blackIsAi ? "🟣 IA" : "🟣 Você";
        StyleActiveButton(_btnCtrlWhite, !whiteIsAi, whiteIsAi);
        StyleActiveButton(_btnCtrlBlack, !blackIsAi, blackIsAi);

        bool anyAi = whiteIsAi || blackIsAi;
        _difficultyGroup.Modulate = anyAi ? Colors.White : new Color(1f, 1f, 1f, 0.4f);
        _btnDiffEasy.Disabled = !anyAi;
        _btnDiffMedium.Disabled = !anyAi;
        _btnDiffMaster.Disabled = !anyAi;

        StyleActiveButton(_btnDiffEasy, difficulty == AiDifficulty.Easy, false);
        StyleActiveButton(_btnDiffMedium, difficulty == AiDifficulty.Medium, false);
        StyleActiveButton(_btnDiffMaster, difficulty == AiDifficulty.Master, false);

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

        foreach (Node child in _moveLogBody.GetChildren()) child.QueueFree();

        if (moveLog.Count == 0)
        {
            var empty = new Label
            {
                Text = "Nenhum movimento registrado ainda.",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            empty.AddThemeFontSizeOverride("font_size", 12);
            empty.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
            _moveLogBody.AddChild(empty);
            _lastMoveSummary.Text = "Aguardando abertura...";
            return;
        }

        for (int i = 0; i < moveLog.Count; i += 2)
        {
            int turnNum = (i / 2) + 1;
            MoveLogEntry whiteMove = moveLog[i];
            MoveLogEntry? blackMove = i + 1 < moveLog.Count ? moveLog[i + 1] : null;

            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 4);
            _moveLogBody.AddChild(row);

            var numLbl = new Label { Text = $"{turnNum}.", CustomMinimumSize = new Vector2(30, 0) };
            numLbl.AddThemeFontSizeOverride("font_size", 11);
            numLbl.AddThemeColorOverride("font_color", Color.FromHtml("#a8a29e"));
            row.AddChild(numLbl);

            row.AddChild(CreateMoveCell(whiteMove, whiteMove.Ply == moveLog.Count));
            if (blackMove != null)
            {
                row.AddChild(CreateMoveCell(blackMove, blackMove.Ply == moveLog.Count));
            }
            else
            {
                var placeholder = new Label { Text = "...", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                placeholder.AddThemeColorOverride("font_color", Color.FromHtml("#57534e"));
                row.AddChild(placeholder);
            }
        }

        MoveLogEntry last = moveLog[^1];
        string sideName = last.Color == PieceColor.White ? "Mármore" : "Obsidiana";
        string sep = last.Color == PieceColor.White ? "." : "...";
        _lastMoveSummary.Text = $"Último: {last.TurnNumber}{sep} {last.SanPt} ({last.From}→{last.To}) • {sideName}";

        CallDeferred(nameof(ScrollLogToBottom));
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
            CustomMinimumSize = new Vector2(0f, 28f),
            Alignment = HorizontalAlignment.Left,
            FocusMode = Control.FocusModeEnum.None,
            ClipText = true
        };
        btn.AddThemeFontSizeOverride("font_size", 11);
        var style = MakeGlassStyle(8, isLatest ? new Color(0.98f, 0.75f, 0.14f, 0.22f) : new Color(1f, 1f, 1f, 0.06f),
            isLatest ? Color.FromHtml("#fcd34d") : new Color(1f, 1f, 1f, 0.08f));
        btn.AddThemeStyleboxOverride("normal", style);
        btn.AddThemeStyleboxOverride("hover", MakeGlassStyle(8, new Color(1f, 1f, 1f, 0.15f)));
        btn.AddThemeColorOverride("font_color", isLatest ? Color.FromHtml("#fef3c7") : Color.FromHtml("#e7e5e4"));

        string fromSq = entry.From;
        string toSq = entry.To;
        btn.MouseEntered += () => MoveLogHovered?.Invoke(fromSq, toSq);
        btn.MouseExited += () => MoveLogHoverExited?.Invoke();
        btn.Pressed += () => MoveLogClicked?.Invoke(fromSq, toSq);
        return btn;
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
    }

    private static Button MakePillButton(string text, string tooltip, bool accentAmber = false)
    {
        var btn = new Button
        {
            Text = text,
            TooltipText = tooltip,
            FocusMode = Control.FocusModeEnum.None
        };
        btn.AddThemeFontSizeOverride("font_size", 12);
        Color bg = accentAmber ? new Color(0.98f, 0.75f, 0.14f, 0.22f) : new Color(1f, 1f, 1f, 0.06f);
        Color border = accentAmber ? new Color(0.99f, 0.83f, 0.30f, 0.45f) : new Color(1f, 1f, 1f, 0.14f);
        btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(16, bg, border));
        btn.AddThemeStyleboxOverride("hover", MakeGlassStyle(16, new Color(1f, 1f, 1f, 0.16f), border));
        btn.AddThemeStyleboxOverride("pressed", MakeGlassStyle(16, new Color(1f, 1f, 1f, 0.22f), border));
        btn.AddThemeColorOverride("font_color", accentAmber ? Color.FromHtml("#fde68a") : Color.FromHtml("#e7e5e4"));
        return btn;
    }

    private static void StyleActiveButton(Button btn, bool activeAmber, bool activePurple)
    {
        if (activeAmber)
        {
            btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(16, new Color(0.98f, 0.75f, 0.14f, 0.24f), new Color(0.99f, 0.83f, 0.30f, 0.45f)));
            btn.AddThemeColorOverride("font_color", Color.FromHtml("#fde68a"));
        }
        else if (activePurple)
        {
            btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(16, new Color(0.66f, 0.33f, 0.97f, 0.22f), new Color(0.75f, 0.52f, 0.99f, 0.42f)));
            btn.AddThemeColorOverride("font_color", Color.FromHtml("#e9d5ff"));
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", MakeGlassStyle(16, new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.14f)));
            btn.AddThemeColorOverride("font_color", Color.FromHtml("#d6d3d1"));
        }
    }

    private static StyleBoxFlat MakeGlassStyle(int radius, Color bg, Color? border = null)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border ?? new Color(1f, 1f, 1f, 0.14f),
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
        return sb;
    }
}
