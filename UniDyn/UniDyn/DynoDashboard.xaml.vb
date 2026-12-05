Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Effects
Imports System.Windows.Shapes
Imports System.Windows.Input

''' <summary>
''' DynoDashboard.xaml.vb
''' Dashboard Utama Dyno KZR DYNOMAS (WPF Cyberpunk Edition)
''' Dilengkapi ATPS Speed Controller (0-5V), Tolok Jarum Analog, Carta Kuasa Realtime, dan Replay Playback
''' </summary>
Partial Public Class DynoDashboard
    Inherits Window

    Private _loadTimer As System.Windows.Threading.DispatcherTimer = Nothing
    Private _loadPanelMode As Integer = 1
    Private _loadReady As Boolean = False
    Private _refreshingLoad As Boolean = False
    Private ReadOnly _editedLoadBoxes As New System.Collections.Generic.HashSet(Of TextBox)
    Private _playbackTimer As System.Windows.Threading.DispatcherTimer = Nothing
    Private _csvDataLines As New List(Of String)()
    Private _playbackIndex As Integer = 0
    Private _isPlaying As Boolean = False
    Private _chartMaxHp As Double = 60.0
    Private _chartMaxNm As Double = 50.0
    Private _chartMaxRpm As Double = 15000.0

    ' Centre chart keeps raw samples (not pixels) so it can be redrawn when the scale or window size changes.
    Private Structure ChartSample
        Public Rpm As Double
        Public Hp As Double
        Public Torq As Double
    End Structure
    Private ReadOnly _chartSamples As New List(Of ChartSample)
    ' BASELINE overlay: run rujukan (cth: air filter stock) yang kekal di graf bila pull / replay baru bermula
    Private ReadOnly _refSamples As New List(Of ChartSample)
    Private _liveRunShown As Integer = Integer.MinValue   ' run number whose live curve is on the chart

    Private _fontGaugeNumbers As New FontFamily(New Uri("pack://application:,,,/"), "./Fonts/#Orbitron, Orbitron, Consolas, Segoe UI")

    Private _darkDialRadialBrush As RadialGradientBrush = Nothing
    Private _darkHubRadialBrush As RadialGradientBrush = Nothing
    Private _themeInitialized As Boolean = False

    Public Property Dial1Channel As Integer = 2    ' Saluran Tolok Kiri (Lalai: Channel 2 - Engine RPM)
    Public Property Dial2Channel As Integer = 15   ' Saluran Tolok Kanan (Lalai: Channel 15 - Linear Speed)

    Public Sub New()
        InitializeComponent()
        AddHandler Loaded, AddressOf DynoDashboard_Loaded
        AddHandler Closed, AddressOf DynoDashboard_Closed
    End Sub

    Private Sub DynoDashboard_Closed(ByVal sender As Object, ByVal e As EventArgs)
        RemoveHandler ThemeManager.ThemeChanged, AddressOf OnThemeChanged
    End Sub

    Private Const DIAL_REG_KEY As String = "Software\KZR\Dynomas"

    Private Function LoadDialChannel(ByVal name As String, ByVal fallback As Integer) As Integer
        Try
            Using key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(DIAL_REG_KEY, False)
                If key IsNot Nothing Then
                    Dim ch As Integer = 0
                    If Integer.TryParse(Convert.ToString(key.GetValue(name)), ch) AndAlso ch >= 1 AndAlso ch <= 27 Then Return ch
                End If
            End Using
        Catch
        End Try
        Return fallback
    End Function

    Private Sub SaveDialChannel(ByVal name As String, ByVal ch As Integer)
        Try
            Using key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(DIAL_REG_KEY)
                key.SetValue(name, ch)
            End Using
        Catch
        End Try
    End Sub

    Private Sub DynoDashboard_Loaded(ByVal sender As Object, ByVal e As RoutedEventArgs)
        InitThemeBrushes()
        AddHandler ThemeManager.ThemeChanged, AddressOf OnThemeChanged

        ' Lalai ikut mockup KZR: kiri Engine RPM (CH3 Eng Calc), kanan Speed (CH15 Linear Speed).
        ' Pilihan user (klik dial) disimpan dalam registry. Gauge skrin lama tak dipakai untuk dial.
        Dial1Channel = LoadDialChannel("Dial1Channel", 3)
        Dial2Channel = LoadDialChannel("Dial2Channel", 15)

        ApplyTheme(ThemeManager.IsLightMode)
        BuildRpmDial()
        BuildSpeedDial()
        BuildChartScale()

        AddHandler ChartGrid.SizeChanged, AddressOf ChartGrid_SizeChanged
        AddHandler RootHost.SizeChanged, AddressOf RootViewbox_SizeChanged
        FitFrameToWindow()

        If UniDyn.Instance IsNot Nothing Then
            RefreshBanner()
        End If

        UpdateOnlineStatus()
        UpdateTelemetry(0)
        StartLoadPanel()

        Dim curGr As Double = If(UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.ActiveGearRatio > 0, UniDyn.Instance.ActiveGearRatio, DefineGlobals.gr)
        If curGr <= 0 Then curGr = 4.0
        BtnRatio.Content = "RATIO: " & curGr.ToString("0.00")
    End Sub

    Private Sub InitThemeBrushes()
        If _themeInitialized Then Return
        _themeInitialized = True
        If DialLeftBezel IsNot Nothing Then
            _darkDialRadialBrush = TryCast(DialLeftBezel.Fill, RadialGradientBrush)
        End If
        If DialLeftHubBg IsNot Nothing Then
            _darkHubRadialBrush = TryCast(DialLeftHubBg.Fill, RadialGradientBrush)
        End If
    End Sub

    Private Sub OnThemeChanged(ByVal isLight As Boolean)
        Dispatcher.Invoke(Sub() ApplyTheme(isLight))
    End Sub

    Public Sub BtnTheme_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ThemeManager.ToggleTheme()
    End Sub

    ''' <summary>
    ''' Mengaplikasikan Tema Antara Muka (Dark Motorsport vs Classic DynoMAS Teal Light)
    ''' </summary>
    Public Sub ApplyTheme(ByVal isLight As Boolean)
        InitThemeBrushes()

        If BtnTheme IsNot Nothing Then
            BtnTheme.Content = If(isLight, "DARK", "LIGHT")
            BtnTheme.ToolTip = If(isLight, "Switch to Dark Motorsport Theme", "Switch to Classic DYNOMAS Teal Light Theme")
        End If

        If isLight Then
            ' ===== CLASSIC DYNOMAS TEAL LIGHT MODE (OPTION B) =====
            Me.Background = New SolidColorBrush(Color.FromRgb(0, 160, 160))
            If MainOuterFrame IsNot Nothing Then
                MainOuterFrame.Background = New SolidColorBrush(Color.FromRgb(0, 196, 196)) ' Iconic DynoMAS v25 Teal (#00C4C4)
                MainOuterFrame.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 120, 120))
            End If

            ' Themed Button & Box Dynamic Brushes
            Resources("ThemeDynoBtnBg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeDynoBtnFg") = New SolidColorBrush(Color.FromRgb(0, 60, 68))
            Resources("ThemeDynoBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 136, 136))

            Resources("ThemeActiveBtnBg") = New SolidColorBrush(Color.FromRgb(0, 136, 136))
            Resources("ThemeActiveBtnFg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeActiveBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 92, 92))

            Resources("ThemeRedBtnBg") = New SolidColorBrush(Color.FromRgb(255, 240, 240))
            Resources("ThemeRedBtnFg") = New SolidColorBrush(Color.FromRgb(180, 20, 30))
            Resources("ThemeRedBtnBorder") = New SolidColorBrush(Color.FromRgb(204, 0, 0))

            Resources("ThemeYellowBtnBg") = New SolidColorBrush(Color.FromRgb(255, 252, 235))
            Resources("ThemeYellowBtnFg") = New SolidColorBrush(Color.FromRgb(128, 90, 0))
            Resources("ThemeYellowBtnBorder") = New SolidColorBrush(Color.FromRgb(212, 160, 0))

            Resources("ThemeRedBoxBg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeRedBoxBorder") = New SolidColorBrush(Color.FromRgb(204, 0, 0))

            Resources("ThemeYellowBoxBg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeYellowBoxBorder") = New SolidColorBrush(Color.FromRgb(212, 160, 0))

            ' Dials: White Dial Faces with Black Ticks/Numbers (Classic DynoMAS v25 Style)
            If DialLeftOuterRing IsNot Nothing Then DialLeftOuterRing.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If DialRightOuterRing IsNot Nothing Then DialRightOuterRing.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))

            ' Light face keeps the KZR teal glow, fading to white at the tick band so dark ticks stay readable
            Dim lightFace As New RadialGradientBrush()
            lightFace.GradientStops.Add(New GradientStop(Color.FromRgb(0, 150, 152), 0.5))
            lightFace.GradientStops.Add(New GradientStop(Color.FromRgb(0, 190, 190), 0.6))
            lightFace.GradientStops.Add(New GradientStop(Color.FromRgb(150, 230, 230), 0.72))
            lightFace.GradientStops.Add(New GradientStop(Color.FromRgb(232, 250, 250), 0.84))
            lightFace.GradientStops.Add(New GradientStop(Colors.White, 1.0))
            lightFace.Freeze()
            If DialLeftBezel IsNot Nothing Then
                DialLeftBezel.Stroke = New SolidColorBrush(Color.FromRgb(0, 140, 140))
                DialLeftBezel.Fill = lightFace
            End If
            If DialRightBezel IsNot Nothing Then
                DialRightBezel.Stroke = New SolidColorBrush(Color.FromRgb(0, 140, 140))
                DialRightBezel.Fill = lightFace
            End If
            If DialLeftHalo IsNot Nothing Then DialLeftHalo.Stroke = Brushes.White
            If DialRightHalo IsNot Nothing Then DialRightHalo.Stroke = Brushes.White

            If DialLeftChamfer IsNot Nothing Then DialLeftChamfer.Stroke = New SolidColorBrush(Color.FromRgb(215, 235, 240))
            If DialRightChamfer IsNot Nothing Then DialRightChamfer.Stroke = New SolidColorBrush(Color.FromRgb(215, 235, 240))

            If DialLeftHubBg IsNot Nothing Then
                DialLeftHubBg.Fill = New SolidColorBrush(Color.FromRgb(255, 255, 255))
                DialLeftHubBg.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            End If
            If DialRightHubBg IsNot Nothing Then
                DialRightHubBg.Fill = New SolidColorBrush(Color.FromRgb(255, 255, 255))
                DialRightHubBg.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            End If

            If DialLeftHubRing IsNot Nothing Then DialLeftHubRing.Stroke = New SolidColorBrush(Color.FromRgb(0, 180, 180))
            If DialRightHubRing IsNot Nothing Then DialRightHubRing.Stroke = New SolidColorBrush(Color.FromRgb(0, 180, 180))

            If TxtDigitalRpm IsNot Nothing Then TxtDigitalRpm.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            If TxtDigitalSpeed IsNot Nothing Then TxtDigitalSpeed.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))

            If TxtDial1Name IsNot Nothing Then TxtDial1Name.Foreground = New SolidColorBrush(Color.FromRgb(0, 80, 95))
            If TxtDial2Name IsNot Nothing Then TxtDial2Name.Foreground = New SolidColorBrush(Color.FromRgb(0, 80, 95))
            If TxtDial1Unit IsNot Nothing Then TxtDial1Unit.Foreground = New SolidColorBrush(Color.FromRgb(100, 120, 130))
            If TxtDial2Unit IsNot Nothing Then TxtDial2Unit.Foreground = New SolidColorBrush(Color.FromRgb(100, 120, 130))

            ' Center Stack Telemetry Numbers (High contrast on white cards)
            If TxtTopHp IsNot Nothing Then TxtTopHp.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If TxtTopRpmDyno IsNot Nothing Then TxtTopRpmDyno.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If TxtTorq IsNot Nothing Then TxtTorq.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If TxtMaxHp IsNot Nothing Then TxtMaxHp.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If TxtMaxNm IsNot Nothing Then TxtMaxNm.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If TxtLoad IsNot Nothing Then TxtLoad.Foreground = New SolidColorBrush(Color.FromRgb(180, 120, 0))

            If TxtTps IsNot Nothing Then TxtTps.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            If TxtTemp IsNot Nothing Then TxtTemp.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            If TxtIat IsNot Nothing Then TxtIat.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            If TxtMap IsNot Nothing Then TxtMap.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            If TxtVolt IsNot Nothing Then TxtVolt.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))

            ' Micro Chart
            If BorderChart IsNot Nothing Then
                BorderChart.Background = Brushes.White
                BorderChart.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 140, 140))
            End If
            If PolylineHp IsNot Nothing Then PolylineHp.Stroke = New SolidColorBrush(Color.FromRgb(0, 102, 204))
            If PolylineTorque IsNot Nothing Then PolylineTorque.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            ApplyBaselineTheme(True)

            ' Bottom Deck & Cards
            If BorderLoadModeCard IsNot Nothing Then
                BorderLoadModeCard.Background = Brushes.White
                BorderLoadModeCard.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 140, 140))
            End If
            If BorderFilePath IsNot Nothing Then
                BorderFilePath.Background = Brushes.White
                BorderFilePath.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 140, 140))
            End If
            If TxtFilePath IsNot Nothing Then TxtFilePath.Foreground = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            If BorderAtpsControl IsNot Nothing Then
                BorderAtpsControl.Background = Brushes.White
                BorderAtpsControl.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 140, 140))
            End If

            If CardGearRatio IsNot Nothing Then
                CardGearRatio.Background = Brushes.White
                CardGearRatio.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 160, 160))
                CardGearRatio.Effect = New DropShadowEffect With {.Color = Colors.Black, .BlurRadius = 24, .Opacity = 0.25, .ShadowDepth = 4}
            End If

            If CardCalMain IsNot Nothing Then
                CardCalMain.Background = Brushes.White
                CardCalMain.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 160, 160))
                CardCalMain.Effect = New DropShadowEffect With {.Color = Colors.Black, .BlurRadius = 24, .Opacity = 0.25, .ShadowDepth = 4}
            End If
            If CardObd IsNot Nothing Then
                CardObd.Background = Brushes.White
                CardObd.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 160, 160))
                CardObd.Effect = New DropShadowEffect With {.Color = Colors.Black, .BlurRadius = 24, .Opacity = 0.25, .ShadowDepth = 4}
            End If

            ' Modal Dynamic Resources (Light Mode)
            Resources("ThemeModalBackdrop") = New SolidColorBrush(Color.FromArgb(160, 0, 40, 40))
            Resources("ThemeModalBg") = Brushes.White
            Resources("ThemeModalBorder") = New SolidColorBrush(Color.FromRgb(0, 168, 168))
            Resources("ThemeModalCardBg") = New SolidColorBrush(Color.FromRgb(244, 249, 249))
            Resources("ThemeModalCardBorder") = New SolidColorBrush(Color.FromRgb(182, 211, 214))
            Resources("ThemeModalHeaderFg") = New SolidColorBrush(Color.FromRgb(0, 106, 114))
            Resources("ThemeModalLabelFg") = New SolidColorBrush(Color.FromRgb(30, 41, 59))
            Resources("ThemeModalNotesFg") = New SolidColorBrush(Color.FromRgb(71, 85, 105))
            Resources("ThemeModalInputBg") = Brushes.White
            Resources("ThemeModalInputFg") = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            Resources("ThemeModalInputBorder") = New SolidColorBrush(Color.FromRgb(148, 163, 184))

            Resources("ThemeRadioFg") = New SolidColorBrush(Color.FromRgb(30, 41, 59))
            Resources("ThemeRadioRingStroke") = New SolidColorBrush(Color.FromRgb(0, 136, 136))
            Resources("ThemeRadioRingFill") = Brushes.White
            Resources("ThemeRadioDotFill") = New SolidColorBrush(Color.FromRgb(0, 136, 136))
            Resources("ThemeRadioCheckedFg") = New SolidColorBrush(Color.FromRgb(0, 96, 104))

            Resources("ThemeComboFg") = New SolidColorBrush(Color.FromRgb(15, 23, 42))
            Resources("ThemeComboToggleBg") = Brushes.White
            Resources("ThemeComboToggleBorder") = New SolidColorBrush(Color.FromRgb(0, 140, 140))
            Resources("ThemeComboToggleArrow") = New SolidColorBrush(Color.FromRgb(0, 106, 114))
            Resources("ThemeComboItemBg") = Brushes.White
            Resources("ThemeComboItemFg") = New SolidColorBrush(Color.FromRgb(30, 41, 59))
            Resources("ThemeComboMenuBg") = Brushes.White
            Resources("ThemeComboMenuBorder") = New SolidColorBrush(Color.FromRgb(0, 140, 140))

            If BadgeCalInertia IsNot Nothing Then
                BadgeCalInertia.Background = New SolidColorBrush(Color.FromRgb(255, 253, 240))
                BadgeCalInertia.BorderBrush = New SolidColorBrush(Color.FromRgb(212, 160, 0))
            End If
            If TxtCalEquivInert IsNot Nothing Then TxtCalEquivInert.Foreground = New SolidColorBrush(Color.FromRgb(153, 101, 0))

            If BadgeCalSaeCf IsNot Nothing Then
                BadgeCalSaeCf.Background = New SolidColorBrush(Color.FromRgb(255, 253, 240))
                BadgeCalSaeCf.BorderBrush = New SolidColorBrush(Color.FromRgb(212, 160, 0))
            End If
            If TxtSaeCf IsNot Nothing Then TxtSaeCf.Foreground = New SolidColorBrush(Color.FromRgb(153, 101, 0))

            If BoxGrCalculatedRpm IsNot Nothing Then
                BoxGrCalculatedRpm.Background = New SolidColorBrush(Color.FromRgb(255, 253, 240))
                BoxGrCalculatedRpm.BorderBrush = New SolidColorBrush(Color.FromRgb(212, 160, 0))
            End If
            If TxtGrCalculatedRpm IsNot Nothing Then TxtGrCalculatedRpm.Foreground = New SolidColorBrush(Color.FromRgb(153, 101, 0))

            If TxtTargetRpmLabel IsNot Nothing Then TxtTargetRpmLabel.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If BorderTargetRpm IsNot Nothing Then
                BorderTargetRpm.Background = Brushes.White
                BorderTargetRpm.BorderBrush = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            End If
            If TxtTargetRpm IsNot Nothing Then TxtTargetRpm.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
        Else
            ' ===== MODERN DARK MOTORSPORT THEME =====
            Me.Background = New SolidColorBrush(Color.FromRgb(0, 2, 4))
            If MainOuterFrame IsNot Nothing Then
                Dim patBrush As Brush = TryCast(FindResource("PerforatedBackground"), Brush)
                If patBrush IsNot Nothing Then MainOuterFrame.Background = patBrush
                MainOuterFrame.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If

            Resources("ThemeDynoBtnBg") = New SolidColorBrush(Color.FromRgb(4, 13, 20))
            Resources("ThemeDynoBtnFg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeDynoBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 168, 184))

            Resources("ThemeActiveBtnBg") = New SolidColorBrush(Color.FromRgb(0, 53, 66))
            Resources("ThemeActiveBtnFg") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeActiveBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 240, 255))

            Resources("ThemeRedBtnBg") = New SolidColorBrush(Color.FromRgb(18, 3, 4))
            Resources("ThemeRedBtnFg") = New SolidColorBrush(Color.FromRgb(255, 77, 94))
            Resources("ThemeRedBtnBorder") = New SolidColorBrush(Color.FromRgb(255, 34, 51))

            Resources("ThemeYellowBtnBg") = New SolidColorBrush(Color.FromRgb(14, 12, 3))
            Resources("ThemeYellowBtnFg") = New SolidColorBrush(Color.FromRgb(255, 229, 0))
            Resources("ThemeYellowBtnBorder") = New SolidColorBrush(Color.FromRgb(255, 229, 0))

            Resources("ThemeRedBoxBg") = New SolidColorBrush(Color.FromRgb(10, 2, 2))
            Resources("ThemeRedBoxBorder") = New SolidColorBrush(Color.FromRgb(255, 34, 34))

            Resources("ThemeYellowBoxBg") = New SolidColorBrush(Color.FromRgb(8, 8, 2))
            Resources("ThemeYellowBoxBorder") = New SolidColorBrush(Color.FromRgb(255, 229, 0))

            If DialLeftOuterRing IsNot Nothing Then DialLeftOuterRing.Stroke = New SolidColorBrush(Color.FromRgb(255, 23, 23))
            If DialRightOuterRing IsNot Nothing Then DialRightOuterRing.Stroke = New SolidColorBrush(Color.FromRgb(255, 23, 23))

            If DialLeftBezel IsNot Nothing Then
                DialLeftBezel.Stroke = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                If _darkDialRadialBrush IsNot Nothing Then DialLeftBezel.Fill = _darkDialRadialBrush
            End If
            If DialRightBezel IsNot Nothing Then
                DialRightBezel.Stroke = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                If _darkDialRadialBrush IsNot Nothing Then DialRightBezel.Fill = _darkDialRadialBrush
            End If

            If DialLeftChamfer IsNot Nothing Then DialLeftChamfer.Stroke = New SolidColorBrush(Color.FromRgb(36, 52, 61))
            If DialRightChamfer IsNot Nothing Then DialRightChamfer.Stroke = New SolidColorBrush(Color.FromRgb(36, 52, 61))

            If DialLeftHubBg IsNot Nothing Then
                If _darkHubRadialBrush IsNot Nothing Then DialLeftHubBg.Fill = _darkHubRadialBrush
                DialLeftHubBg.Stroke = New SolidColorBrush(Color.FromRgb(255, 23, 23))
            End If
            If DialRightHubBg IsNot Nothing Then
                If _darkHubRadialBrush IsNot Nothing Then DialRightHubBg.Fill = _darkHubRadialBrush
                DialRightHubBg.Stroke = New SolidColorBrush(Color.FromRgb(255, 23, 23))
            End If

            If DialLeftHubRing IsNot Nothing Then DialLeftHubRing.Stroke = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If DialRightHubRing IsNot Nothing Then DialRightHubRing.Stroke = New SolidColorBrush(Color.FromRgb(0, 240, 255))

            If TxtDigitalRpm IsNot Nothing Then TxtDigitalRpm.Foreground = Brushes.White
            If TxtDigitalSpeed IsNot Nothing Then TxtDigitalSpeed.Foreground = Brushes.White

            If TxtDial1Name IsNot Nothing Then TxtDial1Name.Foreground = Brushes.White
            If TxtDial2Name IsNot Nothing Then TxtDial2Name.Foreground = Brushes.White
            If TxtDial1Unit IsNot Nothing Then TxtDial1Unit.Foreground = New SolidColorBrush(Color.FromRgb(221, 221, 221))
            If TxtDial2Unit IsNot Nothing Then TxtDial2Unit.Foreground = New SolidColorBrush(Color.FromRgb(221, 221, 221))

            If TxtTopHp IsNot Nothing Then TxtTopHp.Foreground = Brushes.White
            If TxtTopRpmDyno IsNot Nothing Then TxtTopRpmDyno.Foreground = Brushes.White
            If TxtTorq IsNot Nothing Then TxtTorq.Foreground = Brushes.White
            If TxtMaxHp IsNot Nothing Then TxtMaxHp.Foreground = Brushes.White
            If TxtMaxNm IsNot Nothing Then TxtMaxNm.Foreground = Brushes.White
            If TxtLoad IsNot Nothing Then TxtLoad.Foreground = Brushes.White

            If TxtTps IsNot Nothing Then TxtTps.Foreground = Brushes.White
            If TxtTemp IsNot Nothing Then TxtTemp.Foreground = Brushes.White
            If TxtIat IsNot Nothing Then TxtIat.Foreground = Brushes.White
            If TxtMap IsNot Nothing Then TxtMap.Foreground = Brushes.White
            If TxtVolt IsNot Nothing Then TxtVolt.Foreground = Brushes.White

            If BorderChart IsNot Nothing Then
                BorderChart.Background = New SolidColorBrush(Color.FromRgb(2, 20, 23))
                BorderChart.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If
            If PolylineHp IsNot Nothing Then PolylineHp.Stroke = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If PolylineTorque IsNot Nothing Then PolylineTorque.Stroke = New SolidColorBrush(Color.FromRgb(255, 60, 60))
            ApplyBaselineTheme(False)

            If BorderLoadModeCard IsNot Nothing Then
                BorderLoadModeCard.Background = New SolidColorBrush(Color.FromRgb(2, 14, 19))
                BorderLoadModeCard.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If
            If BorderFilePath IsNot Nothing Then
                BorderFilePath.Background = New SolidColorBrush(Color.FromRgb(3, 9, 11))
                BorderFilePath.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If
            If TxtFilePath IsNot Nothing Then TxtFilePath.Foreground = Brushes.White
            If BorderAtpsControl IsNot Nothing Then
                BorderAtpsControl.Background = New SolidColorBrush(Color.FromRgb(3, 8, 10))
                BorderAtpsControl.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If

            If CardGearRatio IsNot Nothing Then
                CardGearRatio.Background = New SolidColorBrush(Color.FromRgb(7, 14, 20))
                CardGearRatio.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                Dim glow As Effect = TryCast(FindResource("CyanGlow"), Effect)
                If glow IsNot Nothing Then CardGearRatio.Effect = glow
            End If

            If CardCalMain IsNot Nothing Then
                CardCalMain.Background = New SolidColorBrush(Color.FromRgb(7, 14, 20))
                CardCalMain.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                Dim glow As Effect = TryCast(FindResource("CyanGlow"), Effect)
                If glow IsNot Nothing Then CardCalMain.Effect = glow
            End If

            If CardObd IsNot Nothing Then
                CardObd.Background = New SolidColorBrush(Color.FromRgb(7, 14, 20))
                CardObd.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                Dim glow As Effect = TryCast(FindResource("CyanGlow"), Effect)
                If glow IsNot Nothing Then CardObd.Effect = glow
            End If

            ' Modal Dynamic Resources (Dark Mode)
            Resources("ThemeModalBackdrop") = New SolidColorBrush(Color.FromArgb(230, 1, 3, 5))
            Resources("ThemeModalBg") = New SolidColorBrush(Color.FromRgb(7, 14, 20))
            Resources("ThemeModalBorder") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeModalCardBg") = New SolidColorBrush(Color.FromRgb(10, 19, 26))
            Resources("ThemeModalCardBorder") = New SolidColorBrush(Color.FromRgb(22, 50, 66))
            Resources("ThemeModalHeaderFg") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeModalLabelFg") = New SolidColorBrush(Color.FromRgb(176, 200, 214))
            Resources("ThemeModalNotesFg") = New SolidColorBrush(Color.FromRgb(138, 162, 175))
            Resources("ThemeModalInputBg") = New SolidColorBrush(Color.FromRgb(7, 16, 23))
            Resources("ThemeModalInputFg") = Brushes.White
            Resources("ThemeModalInputBorder") = New SolidColorBrush(Color.FromRgb(28, 61, 79))

            Resources("ThemeRadioFg") = New SolidColorBrush(Color.FromRgb(208, 232, 242))
            Resources("ThemeRadioRingStroke") = New SolidColorBrush(Color.FromRgb(0, 168, 184))
            Resources("ThemeRadioRingFill") = New SolidColorBrush(Color.FromRgb(5, 12, 18))
            Resources("ThemeRadioDotFill") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeRadioCheckedFg") = New SolidColorBrush(Color.FromRgb(0, 240, 255))

            Resources("ThemeComboFg") = Brushes.White
            Resources("ThemeComboToggleBg") = New SolidColorBrush(Color.FromRgb(9, 18, 23))
            Resources("ThemeComboToggleBorder") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeComboToggleArrow") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeComboItemBg") = New SolidColorBrush(Color.FromRgb(10, 21, 29))
            Resources("ThemeComboItemFg") = New SolidColorBrush(Color.FromRgb(208, 228, 236))
            Resources("ThemeComboMenuBg") = New SolidColorBrush(Color.FromRgb(10, 21, 29))
            Resources("ThemeComboMenuBorder") = New SolidColorBrush(Color.FromRgb(0, 240, 255))

            If BadgeCalInertia IsNot Nothing Then
                BadgeCalInertia.Background = New SolidColorBrush(Color.FromRgb(20, 20, 0))
                BadgeCalInertia.BorderBrush = New SolidColorBrush(Color.FromRgb(255, 229, 0))
            End If
            If TxtCalEquivInert IsNot Nothing Then TxtCalEquivInert.Foreground = New SolidColorBrush(Color.FromRgb(255, 229, 0))

            If BadgeCalSaeCf IsNot Nothing Then
                BadgeCalSaeCf.Background = New SolidColorBrush(Color.FromRgb(20, 20, 0))
                BadgeCalSaeCf.BorderBrush = New SolidColorBrush(Color.FromRgb(255, 229, 0))
            End If
            If TxtSaeCf IsNot Nothing Then TxtSaeCf.Foreground = New SolidColorBrush(Color.FromRgb(255, 229, 0))

            If BoxGrCalculatedRpm IsNot Nothing Then
                BoxGrCalculatedRpm.Background = New SolidColorBrush(Color.FromRgb(4, 9, 14))
                BoxGrCalculatedRpm.BorderBrush = New SolidColorBrush(Color.FromRgb(255, 229, 0))
            End If
            If TxtGrCalculatedRpm IsNot Nothing Then TxtGrCalculatedRpm.Foreground = New SolidColorBrush(Color.FromRgb(255, 230, 0))

            If TxtTargetRpmLabel IsNot Nothing Then TxtTargetRpmLabel.Foreground = Brushes.White
            If BorderTargetRpm IsNot Nothing Then
                BorderTargetRpm.Background = New SolidColorBrush(Color.FromRgb(10, 2, 2))
                BorderTargetRpm.BorderBrush = New SolidColorBrush(Color.FromRgb(255, 34, 34))
            End If
            If TxtTargetRpm IsNot Nothing Then TxtTargetRpm.Foreground = Brushes.White
        End If

        ' Redraw Dials and Chart Scale
        BuildRpmDial()
        BuildSpeedDial()
        BuildChartScale()
    End Sub

    ' Saiz reka bentuk asas frame (tanpa margin 8,6). Frame dilebarkan/ditinggikan ikut nisbah
    ' skrin supaya Viewbox penuh hujung ke hujung tanpa jalur hitam dan tanpa dial jadi bujur.
    Private Const FRAME_BASE_W As Double = 1620
    Private Const FRAME_BASE_H As Double = 910
    Private Const FRAME_MARGIN_X As Double = 16   ' Margin="8,6" -> 8 kiri + 8 kanan
    Private Const FRAME_MARGIN_Y As Double = 12   ' 6 atas + 6 bawah

    Private Sub RootViewbox_SizeChanged(ByVal sender As Object, ByVal e As SizeChangedEventArgs)
        FitFrameToWindow()
    End Sub

    Private Sub FitFrameToWindow()
        ' Ukur RootHost (penuh tetingkap), bukan Viewbox: Viewbox hanya lapor saiz kandungan yang dah diskala.
        If RootHost Is Nothing OrElse MainOuterFrame Is Nothing Then Return
        Dim availW As Double = RootHost.ActualWidth
        Dim availH As Double = RootHost.ActualHeight
        If availW <= 0 OrElse availH <= 0 Then Return

        Dim outerW As Double = FRAME_BASE_W + FRAME_MARGIN_X
        Dim outerH As Double = FRAME_BASE_H + FRAME_MARGIN_Y
        Dim screenAspect As Double = availW / availH

        If screenAspect > outerW / outerH Then
            outerW = outerH * screenAspect   ' Skrin lebih lebar: tambah lebar (lajur tengah *)
        Else
            outerH = outerW / screenAspect   ' Skrin lebih tinggi: tambah tinggi (baris dial *)
        End If

        MainOuterFrame.Width = outerW - FRAME_MARGIN_X
        MainOuterFrame.Height = outerH - FRAME_MARGIN_Y
    End Sub

    Private Sub ChartGrid_SizeChanged(ByVal sender As Object, ByVal e As SizeChangedEventArgs)
        BuildChartScale()
        RedrawChartCurves()
    End Sub

    ' ================= CENTRE CHART: SAMPLES, LIVE PULL, REDRAW =================
    Private Const CHART_LEFT As Double = 36.0
    Private Const CHART_RIGHT As Double = 36.0
    Private Const CHART_TOP As Double = 24.0
    Private Const CHART_BOTTOM As Double = 22.0

    Private Function ChartPoint(ByVal s As ChartSample, ByVal value As Double, ByVal maxVal As Double) As Windows.Point
        Dim w As Double = If(ChartGrid.ActualWidth > 50, ChartGrid.ActualWidth, 620.0)
        Dim h As Double = If(ChartGrid.ActualHeight > 50, ChartGrid.ActualHeight, 220.0)
        Dim plotW As Double = w - CHART_LEFT - CHART_RIGHT
        Dim plotH As Double = h - CHART_TOP - CHART_BOTTOM
        Dim xNorm As Double = Math.Max(0.0, Math.Min(1.0, s.Rpm / _chartMaxRpm))
        Dim yNorm As Double = Math.Max(0.0, Math.Min(1.0, value / maxVal))
        Return New Windows.Point(CHART_LEFT + xNorm * plotW, (h - CHART_BOTTOM) - yNorm * plotH)
    End Function

    Private Sub RedrawChartCurves()
        If PolylineHp Is Nothing OrElse PolylineTorque Is Nothing Then Return
        Dim hpPts As New PointCollection(_chartSamples.Count)
        Dim nmPts As New PointCollection(_chartSamples.Count)
        For Each s As ChartSample In _chartSamples
            hpPts.Add(ChartPoint(s, s.Hp, _chartMaxHp))
            nmPts.Add(ChartPoint(s, s.Torq, _chartMaxNm))
        Next
        PolylineHp.Points = hpPts
        PolylineTorque.Points = nmPts

        If PolylineHpRef IsNot Nothing AndAlso PolylineTorqueRef IsNot Nothing Then
            Dim hpRef As New PointCollection(_refSamples.Count)
            Dim nmRef As New PointCollection(_refSamples.Count)
            For Each s As ChartSample In _refSamples
                hpRef.Add(ChartPoint(s, s.Hp, _chartMaxHp))
                nmRef.Add(ChartPoint(s, s.Torq, _chartMaxNm))
            Next
            PolylineHpRef.Points = hpRef
            PolylineTorqueRef.Points = nmRef
        End If
    End Sub

    ' Kosongkan curve semasa sahaja. BASELINE (_refSamples) sengaja dikekalkan untuk perbandingan.
    Private Sub ClearChartCurves()
        _chartSamples.Clear()
        If PolylineHp IsNot Nothing Then PolylineHp.Points.Clear()
        If PolylineTorque IsNot Nothing Then PolylineTorque.Points.Clear()
        UpdateBaselineDelta()
    End Sub

    ' Adds one valid pull reading. Grows the HP / Nm / RPM scale (and redraws) when a reading goes past it.
    Private Sub AddChartSample(ByVal rpm As Double, ByVal hp As Double, ByVal torq As Double)
        If rpm < 500 OrElse (hp <= 0 AndAlso torq <= 0) Then Return
        Dim s As New ChartSample With {.Rpm = rpm, .Hp = Math.Max(0.0, hp), .Torq = Math.Max(0.0, torq)}
        _chartSamples.Add(s)

        Dim rescale As Boolean = False
        If s.Hp > _chartMaxHp Then _chartMaxHp = Math.Ceiling(s.Hp / 60.0) * 60.0 : rescale = True
        If s.Torq > _chartMaxNm Then _chartMaxNm = Math.Ceiling(s.Torq / 50.0) * 50.0 : rescale = True
        If s.Rpm > _chartMaxRpm Then _chartMaxRpm = Math.Ceiling(s.Rpm / 1000.0) * 1000.0 : rescale = True

        If rescale Then
            BuildChartScale()
            RedrawChartCurves()
        Else
            PolylineHp.Points.Add(ChartPoint(s, s.Hp, _chartMaxHp))
            PolylineTorque.Points.Add(ChartPoint(s, s.Torq, _chartMaxNm))
        End If
        If _refSamples.Count > 0 Then UpdateBaselineDelta()
    End Sub

    ' Live pull from the controller: a new run number while UniDyn is in its pull phase (pullmode 3)
    ' starts a fresh curve; the finished curve stays on screen until the next pull, TARE or a replay.
    Private Sub HandleLivePull(ByVal rpm As Double, ByVal hp As Double, ByVal torq As Double)
        If UniDyn.Instance Is Nothing OrElse IsReplaying() Then Return
        If Not UniDyn.Instance.WpfPullActive Then Return

        Dim runNo As Integer = UniDyn.Instance.WpfRunNumber
        If runNo <> _liveRunShown Then
            _liveRunShown = runNo
            ClearChartCurves()
            _chartMaxHp = 60.0
            _chartMaxNm = 50.0
            _chartMaxRpm = UniDyn.Instance.WpfLiveRpmAxisMax
            FitScaleToBaseline()
            BuildChartScale()
            RedrawChartCurves()
        End If
        AddChartSample(rpm, hp, torq)
    End Sub

    ' ================= BASELINE OVERLAY (perbandingan cepat: stock vs aftermarket) =================

    ' Besarkan skala HP / Nm / RPM supaya BASELINE muat (langkah sama seperti AddChartSample).
    Private Sub FitScaleToBaseline()
        For Each s As ChartSample In _refSamples
            If s.Hp > _chartMaxHp Then _chartMaxHp = Math.Ceiling(s.Hp / 60.0) * 60.0
            If s.Torq > _chartMaxNm Then _chartMaxNm = Math.Ceiling(s.Torq / 50.0) * 50.0
            If s.Rpm > _chartMaxRpm Then _chartMaxRpm = Math.Ceiling(s.Rpm / 1000.0) * 1000.0
        Next
    End Sub

    Private Shared Function PeakOf(ByVal list As List(Of ChartSample), ByVal useHp As Boolean) As Double
        Dim peak As Double = 0
        For Each s As ChartSample In list
            Dim v As Double = If(useHp, s.Hp, s.Torq)
            If v > peak Then peak = v
        Next
        Return peak
    End Function

    Private Shared Function FormatDelta(ByVal tag As String, ByVal baseVal As Double, ByVal curVal As Double, ByVal hasCur As Boolean) As String
        Dim ci As Globalization.CultureInfo = Globalization.CultureInfo.InvariantCulture
        If Not hasCur Then Return String.Format(ci, "{0} {1,5:0.0} -> -", tag, baseVal)
        Dim d As Double = curVal - baseVal
        Dim pct As Double = If(baseVal > 0.01, d / baseVal * 100.0, 0.0)
        Return String.Format(ci, "{0} {1,5:0.0} -> {2,5:0.0}  {3}{4:0.0} ({3}{5:0.0}%)",
                             tag, baseVal, curVal, If(d >= 0, "+", "-"), Math.Abs(d), Math.Abs(pct))
    End Function

    ' Kemas kini legend: puncak HP / Nm BASELINE berbanding run semasa, hijau = naik, merah = turun.
    Private Sub UpdateBaselineDelta()
        If BorderBaseLegend Is Nothing Then Return
        If _refSamples.Count = 0 Then
            BorderBaseLegend.Visibility = Visibility.Collapsed
            Return
        End If
        BorderBaseLegend.Visibility = Visibility.Visible

        Dim hasCur As Boolean = _chartSamples.Count > 0
        Dim baseHp As Double = PeakOf(_refSamples, True)
        Dim baseNm As Double = PeakOf(_refSamples, False)
        Dim curHp As Double = PeakOf(_chartSamples, True)
        Dim curNm As Double = PeakOf(_chartSamples, False)

        TxtDeltaHp.Text = FormatDelta("HP", baseHp, curHp, hasCur)
        TxtDeltaNm.Text = FormatDelta("Nm", baseNm, curNm, hasCur)
        TxtDeltaHp.Foreground = DeltaBrush(curHp - baseHp, hasCur)
        TxtDeltaNm.Foreground = DeltaBrush(curNm - baseNm, hasCur)
    End Sub

    Private Function DeltaBrush(ByVal d As Double, ByVal hasCur As Boolean) As Brush
        Dim isLight As Boolean = ThemeManager.IsLightMode
        If Not hasCur OrElse Math.Abs(d) < 0.05 Then
            Return If(isLight, New SolidColorBrush(Color.FromRgb(15, 23, 42)), Brushes.White)
        End If
        If d > 0 Then
            Return If(isLight, New SolidColorBrush(Color.FromRgb(0, 140, 60)), New SolidColorBrush(Color.FromRgb(60, 255, 120)))
        End If
        Return If(isLight, New SolidColorBrush(Color.FromRgb(204, 0, 0)), New SolidColorBrush(Color.FromRgb(255, 80, 80)))
    End Function

    ' Warna BASELINE ikut tema: warna sama dengan curve semasa, tetapi putus-putus & malap (Opacity dari XAML).
    Private Sub ApplyBaselineTheme(ByVal isLight As Boolean)
        Dim hpCol As Color = If(isLight, Color.FromRgb(0, 102, 204), Color.FromRgb(0, 240, 255))
        Dim nmCol As Color = If(isLight, Color.FromRgb(204, 0, 0), Color.FromRgb(255, 60, 60))
        Dim textBrush As Brush = If(isLight, New SolidColorBrush(Color.FromRgb(15, 23, 42)), Brushes.White)
        Dim edgeBrush As Brush = If(isLight, New SolidColorBrush(Color.FromArgb(110, 0, 140, 140)), New SolidColorBrush(Color.FromArgb(85, 0, 240, 255)))

        If PolylineHpRef IsNot Nothing Then PolylineHpRef.Stroke = New SolidColorBrush(hpCol)
        If PolylineTorqueRef IsNot Nothing Then PolylineTorqueRef.Stroke = New SolidColorBrush(nmCol)
        If LineLegendBase IsNot Nothing Then LineLegendBase.Stroke = New SolidColorBrush(hpCol)
        If LineLegendRun IsNot Nothing Then LineLegendRun.Stroke = New SolidColorBrush(hpCol)
        If BorderBaseLegend IsNot Nothing Then
            BorderBaseLegend.Background = If(isLight, New SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), New SolidColorBrush(Color.FromArgb(204, 2, 20, 23)))
            BorderBaseLegend.BorderBrush = edgeBrush
        End If
        For Each tb As TextBox In {TxtBaseName, TxtRunName}
            If tb Is Nothing Then Continue For
            tb.Foreground = textBrush
            tb.CaretBrush = textBrush
            tb.BorderBrush = edgeBrush
        Next
        UpdateBaselineDelta()
    End Sub

    Private Sub SetBaseline(ByVal samples As IEnumerable(Of ChartSample))
        _refSamples.Clear()
        _refSamples.AddRange(samples)
        FitScaleToBaseline()
        BuildChartScale()
        RedrawChartCurves()
        UpdateBaselineDelta()
    End Sub

    ' SET BASE: curve yang sedang dipaparkan (pull terakhir / replay) menjadi BASELINE.
    Private Sub BtnSetBase_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If _chartSamples.Count < 5 Then
            MessageBox.Show("No run on the graph yet. Do a pull or RUN PULL a CSV file first, then press SET BASE.",
                            "Baseline", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        SetBaseline(New List(Of ChartSample)(_chartSamples))
        ' Curve semasa kini = BASELINE, jadi kosongkan supaya pull seterusnya dibandingkan dengannya
        ClearChartCurves()
        _liveRunShown = Integer.MinValue
        If TxtRunName IsNot Nothing AndAlso TxtBaseName IsNot Nothing Then TxtRunName.Focus()
    End Sub

    ' LOAD BASE: fail run CSV (format sama seperti RUN PULL) dijadikan BASELINE.
    Private Sub BtnLoadBase_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim ofd As New Microsoft.Win32.OpenFileDialog()
        ofd.Filter = "Dyno Run CSV (*.csv)|*.csv|All Files (*.*)|*.*"
        ofd.Title = "Select Baseline Run File (CSV)"
        Dim cur As String = If(TxtFilePath IsNot Nothing, TxtFilePath.Text, "")
        If Not String.IsNullOrWhiteSpace(cur) AndAlso IO.File.Exists(cur) Then
            ofd.InitialDirectory = IO.Path.GetDirectoryName(cur)
        ElseIf IO.Directory.Exists("C:\Dynomas") Then
            ofd.InitialDirectory = "C:\Dynomas"
        End If
        If ofd.ShowDialog() <> True Then Return

        Try
            Dim samples As List(Of ChartSample) = ReadCsvChartSamples(ofd.FileName)
            If samples.Count < 5 Then
                MessageBox.Show("No usable pull data (RPM / HP / Torque) found in this CSV file.",
                                "Baseline", MessageBoxButton.OK, MessageBoxImage.Information)
                Return
            End If
            SetBaseline(samples)
            If TxtBaseName IsNot Nothing Then
                Dim nm As String = IO.Path.GetFileNameWithoutExtension(ofd.FileName).ToUpperInvariant()
                TxtBaseName.Text = If(nm.Length > 16, nm.Substring(0, 16), nm)
            End If
        Catch ex As Exception
            MessageBox.Show("Error opening file: " & ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Sub BtnClearBase_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        _refSamples.Clear()
        If PolylineHpRef IsNot Nothing Then PolylineHpRef.Points.Clear()
        If PolylineTorqueRef IsNot Nothing Then PolylineTorqueRef.Points.Clear()
        UpdateBaselineDelta()
    End Sub

    ' Baca fail run CSV DYNOMAS kepada sampel carta (lajur & penapis sama seperti PlaybackTimer_Tick + AddChartSample).
    Private Function ReadCsvChartSamples(ByVal filePath As String) As List(Of ChartSample)
        Dim result As New List(Of ChartSample)
        Dim ci As Globalization.CultureInfo = Globalization.CultureInfo.InvariantCulture
        Dim ns As Globalization.NumberStyles = Globalization.NumberStyles.Any
        Dim headerFound As Boolean = False
        For Each line As String In IO.File.ReadAllLines(filePath)
            Dim trimmed As String = line.Trim()
            If trimmed.Length = 0 Then Continue For
            If Not headerFound Then
                headerFound = trimmed.StartsWith("Time,", StringComparison.OrdinalIgnoreCase)
                Continue For
            End If
            Dim cols As String() = trimmed.Split(","c)
            If cols.Length < 7 Then Continue For
            Dim rpm, torq, hp As Double
            Double.TryParse(cols(3).Trim(), ns, ci, rpm)
            If rpm <= 0 Then Double.TryParse(cols(2).Trim(), ns, ci, rpm)
            If rpm <= 0 Then Double.TryParse(cols(1).Trim(), ns, ci, rpm)
            Double.TryParse(cols(6).Trim(), ns, ci, torq)
            If cols.Length > 8 Then Double.TryParse(cols(8).Trim(), ns, ci, hp)
            If rpm < 500 OrElse rpm > 30000 OrElse (hp <= 0 AndAlso torq <= 0) Then Continue For
            result.Add(New ChartSample With {.Rpm = rpm, .Hp = Math.Max(0.0, hp), .Torq = Math.Max(0.0, torq)})
        Next
        Return result
    End Function

    ''' <summary>
    ''' Membina semula semua tolok (Kiri & Kanan) berasaskan konfigurasi saluran terkini
    ''' </summary>
    Public Sub RebuildAllDials()
        BuildRpmDial()
        BuildSpeedDial()
        UpdateTelemetry(0)
    End Sub

    ''' <summary>
    ''' Melukis senggatan dan nombor untuk tolok Bulat Kiri (Dial 1)
    ''' </summary>
    Private Sub BuildRpmDial()
        BuildDial(CanvasRpmDial, Dial1Channel, True)
    End Sub

    ''' <summary>
    ''' Melukis senggatan dan nombor untuk tolok Bulat Kanan (Dial 2)
    ''' </summary>
    Private Sub BuildSpeedDial()
        BuildDial(CanvasSpeedDial, Dial2Channel, False)
    End Sub

    ''' <summary>
    ''' Fungsi generik melukis muka tolok analog berasaskan parameter saluran UniDyn:
    ''' Min, Max, Major Tix, Minor Tix, A1 (Redline/Alarm), Name, Units & Decimals
    ''' </summary>
    Private Sub BuildDial(ByVal canvas As Canvas, ByVal ch As Integer, ByVal isLeftDial As Boolean)
        canvas.Children.Clear()

        Dim minVal As Double = 0.0
        Dim maxVal As Double = If(isLeftDial, 15000.0, 240.0)
        Dim majorTicks As Integer = If(isLeftDial, 15, 12)
        Dim minorTicks As Integer = 5      ' Minor Ticks 0 = lalai 5; 1 = tiada senggatan kecil
        Dim redline As Double = If(isLeftDial, 10000.0, 120.0)
        Dim alarm2 As Double = 0.0
        Dim chName As String = If(isLeftDial, "ENGINE", "SPEED")
        Dim chUnit As String = If(isLeftDial, "RPM", "KM/H")
        Dim chDec As String = "N0"

        If UniDyn.Instance IsNot Nothing AndAlso ch >= 1 AndAlso ch <= 50 Then
            If UniDyn.Instance.amin(ch) <> 0 OrElse UniDyn.Instance.amax(ch) <> 0 Then
                minVal = UniDyn.Instance.amin(ch)
                maxVal = UniDyn.Instance.amax(ch)
            End If
            If UniDyn.Instance.amajtix(ch) > 0 Then majorTicks = UniDyn.Instance.amajtix(ch)
            If UniDyn.Instance.amintix(ch) > 0 Then minorTicks = Math.Min(UniDyn.Instance.amintix(ch), 20)
            redline = UniDyn.Instance.a1(ch)
            alarm2 = UniDyn.Instance.a2(ch)
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.alab(ch)) Then chName = UniDyn.Instance.alab(ch)
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.auni(ch)) Then chUnit = UniDyn.Instance.auni(ch)
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.adec(ch)) Then chDec = UniDyn.Instance.adec(ch)
        End If

        ' Semua gauge mula di sudut yang sama; nilai di sudut itu ialah Min channel (boleh negatif).
        If maxVal <= minVal Then maxVal = minVal + 100.0
        If majorTicks <= 0 Then majorTicks = 10
        If minorTicks < 1 Then minorTicks = 1

        ' Zon alarm: Alarm 1 = amaran (kuning), Alarm 2 = bahaya (merah). Kalau satu saja diisi, ia merah. 0 = tiada.
        Dim has1 As Boolean = (redline <> 0 AndAlso redline > minVal)
        Dim has2 As Boolean = (alarm2 <> 0 AndAlso alarm2 > minVal AndAlso (Not has1 OrElse alarm2 > redline))
        Dim redFrom As Double = If(has2, alarm2, If(has1, redline, Double.MaxValue))
        Dim amberFrom As Double = If(has1 AndAlso has2, redline, Double.MaxValue)

        Dim cx As Double = 200.0
        Dim cy As Double = 200.0
        Dim rTicks As Double = 180.0
        Dim rNums As Double = 148.0
        Dim startAngle As Double = 135.0
        Dim sweepAngle As Double = 270.0
        Dim range As Double = maxVal - minVal
        Dim stepVal As Double = range / CDbl(majorTicks)

        ' Mockup style: RPM dials are labelled in thousands (0, 0.8, 1.6 ... or 1, 2, 3) so 4-digit labels never collide.
        Dim isRpmK As Boolean = (chUnit.ToUpper().Contains("RPM") AndAlso maxVal >= 1000.0)
        Dim redBrightR As Byte = If(ThemeManager.IsLightMode, CByte(204), CByte(255))
        Dim redBrightG As Byte = If(ThemeManager.IsLightMode, CByte(0), CByte(40))
        Dim amberColor As Color = If(ThemeManager.IsLightMode, Color.FromRgb(217, 119, 6), Color.FromRgb(255, 190, 0))
        Dim eps As Double = range * 0.000001

        For i As Integer = 0 To majorTicks
            Dim frac As Double = i / CDbl(majorTicks)
            Dim deg As Double = startAngle + (frac * sweepAngle)
            Dim rad As Double = (deg * Math.PI) / 180.0
            Dim val As Double = minVal + (i * stepVal)

            Dim isRedline As Boolean = (val >= redFrom - eps)
            Dim isAmber As Boolean = (Not isRedline AndAlso val >= amberFrom - eps)
            Dim isLight As Boolean = ThemeManager.IsLightMode
            Dim zoneBrush As New SolidColorBrush(If(isAmber, amberColor, Color.FromRgb(redBrightR, redBrightG, redBrightG)))
            Dim tickBrush As Brush = If(isRedline OrElse isAmber, zoneBrush, If(isLight, New SolidColorBrush(Color.FromRgb(20, 25, 30)), New SolidColorBrush(Color.FromRgb(255, 255, 255))))
            Dim numBrush As Brush = If(isRedline OrElse isAmber, zoneBrush, If(isLight, New SolidColorBrush(Color.FromRgb(15, 23, 42)), New SolidColorBrush(Color.FromRgb(255, 255, 255))))

            Dim tickLen As Double = 18.0
            Dim x1 As Double = cx + ((rTicks - tickLen) * Math.Cos(rad))
            Dim y1 As Double = cy + ((rTicks - tickLen) * Math.Sin(rad))
            Dim x2 As Double = cx + (rTicks * Math.Cos(rad))
            Dim y2 As Double = cy + (rTicks * Math.Sin(rad))

            Dim line As New Line() With {
                .X1 = x1,
                .Y1 = y1,
                .X2 = x2,
                .Y2 = y2,
                .Stroke = tickBrush,
                .StrokeThickness = 2.8
            }
            canvas.Children.Add(line)

            Dim nx As Double = cx + (rNums * Math.Cos(rad))
            Dim ny As Double = cy + (rNums * Math.Sin(rad))

            Dim numStr As String = ""
            If isRpmK Then
                numStr = (val / 1000.0).ToString("0.#")
            ElseIf stepVal >= 1.0 Then
                numStr = Math.Round(val).ToString()
            ElseIf stepVal >= 0.1 Then
                numStr = val.ToString("0.0")
            Else
                numStr = val.ToString("0.00")
            End If

            Dim fSize As Double = If(numStr.Length <= 2, 17.0, If(numStr.Length = 3, 14.0, 11.5))
            Dim boxW As Double = If(numStr.Length <= 2, 32.0, If(numStr.Length = 3, 38.0, 44.0))
            Dim boxH As Double = 22.0

            Dim txt As New TextBlock() With {
                .Text = numStr,
                .Foreground = numBrush,
                .FontSize = fSize,
                .FontWeight = FontWeights.Bold,
                .FontStyle = FontStyles.Italic,
                .FontFamily = _fontGaugeNumbers,
                .Width = boxW,
                .Height = boxH,
                .TextAlignment = TextAlignment.Center
            }
            Canvas.SetLeft(txt, nx - (boxW / 2.0))
            Canvas.SetTop(txt, ny - (boxH / 2.0))
            canvas.Children.Add(txt)

            If i < majorTicks AndAlso minorTicks > 1 Then
                For subTick As Integer = 1 To minorTicks - 1
                    Dim subFrac As Double = (i + (subTick / CDbl(minorTicks))) / CDbl(majorTicks)
                    Dim subDeg As Double = startAngle + (subFrac * sweepAngle)
                    Dim subRad As Double = (subDeg * Math.PI) / 180.0
                    Dim subVal As Double = minVal + (subFrac * range)

                    Dim isSubRed As Boolean = (subVal >= redFrom - eps)
                    Dim isSubAmber As Boolean = (Not isSubRed AndAlso subVal >= amberFrom - eps)
                    Dim subBrush As Brush = If(isSubRed, New SolidColorBrush(Color.FromRgb(redBrightR, redBrightG, redBrightG)), If(isSubAmber, New SolidColorBrush(amberColor), If(isLight, New SolidColorBrush(Color.FromRgb(20, 25, 30)), New SolidColorBrush(Color.FromArgb(230, 255, 255, 255)))))

                    Dim isMid As Boolean = (minorTicks Mod 2 = 0 AndAlso subTick = (minorTicks \ 2))
                    Dim subLen As Double = If(isMid, 11.0, 8.0)
                    Dim subThick As Double = If(isMid, 2.0, 1.5)

                    Dim sx1 As Double = cx + ((rTicks - subLen) * Math.Cos(subRad))
                    Dim sy1 As Double = cy + ((rTicks - subLen) * Math.Sin(subRad))
                    Dim sx2 As Double = cx + (rTicks * Math.Cos(subRad))
                    Dim sy2 As Double = cy + (rTicks * Math.Sin(subRad))

                    Dim sline As New Line() With {
                        .X1 = sx1,
                        .Y1 = sy1,
                        .X2 = sx2,
                        .Y2 = sy2,
                        .Stroke = subBrush,
                        .StrokeThickness = subThick
                    }
                    canvas.Children.Add(sline)
                Next
            End If
        Next

        ' Update Center Dial Labels
        If isLeftDial Then
            If TxtDial1Name IsNot Nothing Then TxtDial1Name.Text = chName.ToUpper()
            If TxtDial1Unit IsNot Nothing Then
                TxtDial1Unit.Text = If(isRpmK, String.Format("- {0} x1000 -", chUnit.ToUpper()), String.Format("- {0} -", chUnit.ToUpper()))
            End If
        Else
            If TxtDial2Name IsNot Nothing Then TxtDial2Name.Text = chName.ToUpper()
            If TxtDial2Unit IsNot Nothing Then
                TxtDial2Unit.Text = If(isRpmK, String.Format("- {0} x1000 -", chUnit.ToUpper()), String.Format("- {0} -", chUnit.ToUpper()))
            End If
        End If
    End Sub

'' <summary>
    ''' Melukis grid dan skala carta Dyno (Horsepower kiri, Torque kanan, RPM bawah)
    ''' </summary>
    Public Sub BuildChartScale()
        CanvasChartScale.Children.Clear()

        Dim w As Double = If(ChartGrid.ActualWidth > 50, ChartGrid.ActualWidth, 620.0)
        Dim h As Double = If(ChartGrid.ActualHeight > 50, ChartGrid.ActualHeight, 220.0)

        Dim leftMargin As Double = 36.0
        Dim rightMargin As Double = 36.0
        Dim topMargin As Double = 24.0
        Dim bottomMargin As Double = 22.0

        Dim plotW As Double = w - leftMargin - rightMargin
        Dim plotH As Double = h - topMargin - bottomMargin
        If plotW <= 0 OrElse plotH <= 0 Then Return

        Dim isLight As Boolean = ThemeManager.IsLightMode
        Dim gridBrush As Brush = If(isLight, New SolidColorBrush(Color.FromRgb(215, 230, 235)), New SolidColorBrush(Color.FromArgb(50, 0, 240, 255)))
        Dim hpBrush As Brush = If(isLight, New SolidColorBrush(Color.FromRgb(0, 102, 204)), New SolidColorBrush(Color.FromRgb(0, 240, 255)))
        Dim torqBrush As Brush = If(isLight, New SolidColorBrush(Color.FromRgb(204, 0, 0)), New SolidColorBrush(Color.FromRgb(255, 60, 60)))
        Dim rpmBrush As Brush = If(isLight, New SolidColorBrush(Color.FromRgb(70, 90, 105)), New SolidColorBrush(Color.FromRgb(140, 180, 200)))

        ' 1. Garisan grid mendatar (Horizontal Grid Lines - 4 langkah = 5 garisan)
        For stepIdx As Integer = 0 To 4
            Dim frac As Double = stepIdx / 4.0
            Dim y As Double = (h - bottomMargin) - (frac * plotH)

            Dim gLine As New Line() With {
                .X1 = leftMargin,
                .Y1 = y,
                .X2 = w - rightMargin,
                .Y2 = y,
                .Stroke = gridBrush,
                .StrokeThickness = 1.0
            }
            CanvasChartScale.Children.Add(gLine)

            ' Nilai Paksi HP (Kiri)
            Dim valHp As Integer = CInt(Math.Round(frac * _chartMaxHp))
            Dim txtHp As New TextBlock() With {
                .Text = valHp.ToString(),
                .Foreground = hpBrush,
                .FontSize = 9.5,
                .FontWeight = FontWeights.Bold,
                .Width = 30,
                .TextAlignment = TextAlignment.Right
            }
            Canvas.SetLeft(txtHp, leftMargin - 33)
            Canvas.SetTop(txtHp, y - 7)
            CanvasChartScale.Children.Add(txtHp)

            ' Nilai Paksi Torque Nm (Kanan)
            Dim valTorq As Integer = CInt(Math.Round(frac * _chartMaxNm))
            Dim txtTorq As New TextBlock() With {
                .Text = valTorq.ToString(),
                .Foreground = torqBrush,
                .FontSize = 9.5,
                .FontWeight = FontWeights.Bold,
                .Width = 30,
                .TextAlignment = TextAlignment.Left
            }
            Canvas.SetLeft(txtTorq, w - rightMargin + 5)
            Canvas.SetTop(txtTorq, y - 7)
            CanvasChartScale.Children.Add(txtTorq)
        Next

        ' 2. Garisan grid menegak & Skala RPM (0 hingga _chartMaxRpm, ikut julat dial)
        Dim maxRpm As Double = If(_chartMaxRpm >= 1000, _chartMaxRpm, 15000.0)
        Dim stepRpm As Integer = 1000
        For Each cand As Integer In {1000, 2000, 2500, 5000, 10000}
            stepRpm = cand
            If maxRpm / cand <= 8 Then Exit For
        Next
        Dim rpmSteps As New List(Of Integer)
        Dim rr As Integer = 0
        While rr < maxRpm - stepRpm * 0.4
            rpmSteps.Add(rr)
            rr += stepRpm
        End While
        rpmSteps.Add(CInt(maxRpm))
        For Each r As Integer In rpmSteps
            Dim frac As Double = r / maxRpm
            Dim x As Double = leftMargin + (frac * plotW)

            Dim gLine As New Line() With {
                .X1 = x,
                .Y1 = topMargin,
                .X2 = x,
                .Y2 = h - bottomMargin,
                .Stroke = gridBrush,
                .StrokeThickness = 1.0
            }
            CanvasChartScale.Children.Add(gLine)

            Dim label As String = If(r = 0, "0", (r / 1000.0).ToString("0.#", Globalization.CultureInfo.InvariantCulture) & "k")
            Dim txtRpm As New TextBlock() With {
                .Text = label,
                .Foreground = rpmBrush,
                .FontSize = 9.5,
                .FontWeight = FontWeights.SemiBold,
                .Width = 30,
                .TextAlignment = TextAlignment.Center
            }
            Canvas.SetLeft(txtRpm, x - 15)
            Canvas.SetTop(txtRpm, h - bottomMargin + 3)
            CanvasChartScale.Children.Add(txtRpm)
        Next
    End Sub

    ''' <summary>
    ''' Fungsi kemas kini pusingan jarum dan nombor digital asas
    ''' </summary>
    Public Sub UpdateTelemetry(ByVal rpm As Double)
        Dim speedKmh As Double = (rpm / 15000.0) * 215.0
        Dim hp As Double = If(rpm > 0, (rpm / 15000.0) * 48.0, 0.0)
        Dim torq As Double = If(rpm > 0, Math.Round(30.0 + (Math.Sin(rpm / 2000.0) * 10.0), 1), 0.0)
        Dim loadPct As Double = If(rpm > 0, Math.Round((rpm / 15000.0) * 80.0), 0.0)
        Dim tps As Double = If(rpm > 0, Math.Round((rpm / 15000.0) * 100.0), 0.0)
        Dim temp As Double = If(rpm > 0, Math.Round(38.0 + ((rpm / 15000.0) * 15.0)), 0.0)

        UpdateFromRealDyno(rpm, speedKmh, hp, torq, loadPct, tps, temp)
    End Sub

    ' ================= ATPS / SPEED CONTROLLER EVENT HANDLERS =================
    Private Sub SliderAtps_ValueChanged(ByVal sender As Object, ByVal e As RoutedPropertyChangedEventArgs(Of Double))
        Dim pct As Double = e.NewValue
        Dim volt As Double = (pct / 100.0) * 5.0
        If TxtAtpsVal IsNot Nothing Then
            TxtAtpsVal.Text = String.Format("{0:0.0}% ({1:0.00}V)", pct, volt)
        End If
        If BtnFan IsNot Nothing Then SetActiveStyle(BtnFan, pct > 0)    ' butang menyala selagi kipas ada output
        SendAtpsToController(pct)
    End Sub

    Private Sub SliderAtps_MouseUp(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        If SliderAtps IsNot Nothing Then
            SendAtpsToController(SliderAtps.Value)
        End If
    End Sub

    Private Sub BtnAtpsZero_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If SliderAtps IsNot Nothing Then
            SliderAtps.Value = 0
        End If
        SendAtpsToController(0)
    End Sub

    Private Sub BtnAtpsPreset_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim btn As Button = TryCast(sender, Button)
        If btn IsNot Nothing AndAlso btn.Tag IsNot Nothing Then
            Dim val As Double
            If Double.TryParse(btn.Tag.ToString(), val) Then
                If SliderAtps IsNot Nothing Then
                    SliderAtps.Value = val
                End If
                SendAtpsToController(val)
            End If
        End If
    End Sub

    Private Sub BtnAtpsMinus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If SliderAtps IsNot Nothing Then
            SliderAtps.Value = Math.Max(0, SliderAtps.Value - 2.0)
        End If
    End Sub

    Private Sub BtnAtpsPlus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If SliderAtps IsNot Nothing Then
            SliderAtps.Value = Math.Min(100, SliderAtps.Value + 2.0)
        End If
    End Sub

    Private Sub SendAtpsToController(ByVal pct As Double)
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.SendAtpsOutput(pct)
        End If
    End Sub

    ' ================= ON-LINE COM STATUS =================
    Private Sub BtnOnline_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then
            If Not UniDyn.Instance.CheckComConnected() Then
                UniDyn.Instance.ChooseComPortFromWpf()
            End If
        End If
        UpdateOnlineStatus()
    End Sub

    ' ================= FULLSCREEN & KEYBOARD SHORTCUTS =================
    Private Sub BtnFullscreen_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ToggleFullscreen()
    End Sub

    Private Sub DynoDashboard_KeyDown(ByVal sender As Object, ByVal e As KeyEventArgs)
        If e.Key = Key.Escape Then
            If GaugeMenuOverlay.Visibility = Visibility.Visible Then
                CloseGaugeMenu()
                e.Handled = True
            ElseIf SettingMenuOverlay.Visibility = Visibility.Visible Then
                CloseSettingMenu()
                e.Handled = True
            ElseIf ModalObdOverlay.Visibility = Visibility.Visible Then
                CloseObdModal()
                e.Handled = True
            ElseIf ModalGearRatioOverlay.Visibility = Visibility.Visible Then
                CloseGearRatioModal()
                e.Handled = True
            ElseIf ModalCalOverlay.Visibility = Visibility.Visible Then
                ModalCalOverlay.Visibility = Visibility.Collapsed
                e.Handled = True
            ElseIf Me.WindowStyle = WindowStyle.None Then
                Me.WindowStyle = WindowStyle.SingleBorderWindow
                Me.WindowState = WindowState.Normal
                e.Handled = True
            End If
        ElseIf e.Key = Key.Enter Then
            If ModalGearRatioOverlay.Visibility = Visibility.Visible Then
                BtnGrSet_Click(Nothing, Nothing)
                e.Handled = True
            End If
        ElseIf e.Key = Key.F11 Then
            ToggleFullscreen()
            e.Handled = True
        End If
    End Sub

    ' ================= SETTINGS & CLEAN EXIT =================
    ' ================= MODERN CALIBRATION MODAL HANDLERS =================
    Private _channelsInitialized As Boolean = False
    Private _isSwitchingChannel As Boolean = False
    Private _currentChannelIndex As Integer = -1

    ' ===== Menu SETTING: LOAD / SAVE / CALIBRATION / LOG OUT =====
    Private Sub BtnSetting_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        SettingMenuOverlay.Visibility = Visibility.Visible
        BtnSetting.Visibility = Visibility.Hidden
    End Sub

    Private Sub CloseSettingMenu()
        SettingMenuOverlay.Visibility = Visibility.Collapsed
        BtnSetting.Visibility = Visibility.Visible
    End Sub

    Private Sub SettingMenuBackdrop_Click(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        CloseSettingMenu()
        e.Handled = True
    End Sub

    Private Sub BtnMenuLoad_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseSettingMenu()
        If UniDyn.Instance Is Nothing Then Return
        If Not UniDyn.Instance.LoadViewFromWpf() Then Return

        ' Skala dial, banner, nisbah gear dan panel load ikut setting yang baru dimuatkan
        RebuildAllDials()
        RefreshBanner()
        If UniDyn.Instance.ActiveGearRatio > 0 Then BtnRatio.Content = "RATIO: " & UniDyn.Instance.ActiveGearRatio.ToString("0.00")
        RefreshLoadPanel()
    End Sub

    Private Sub BtnMenuSave_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseSettingMenu()
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.SaveViewFromWpf()
    End Sub

    Private Sub BtnMenuCalibration_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseSettingMenu()
        ShowCalibrationModal()
    End Sub

    ' Sama macam Exit software lama: OnClosed -> ExitFromWpf (load 0, simpan calibration, tutup)
    Private Sub BtnMenuLogOut_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseSettingMenu()
        Me.Close()
    End Sub

    Private Sub ShowCalibrationModal()
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.PrepareCalsData()

            ' 1. Tab 1: Shop & Vehicle
            TxtCalTitle.Text = UniDyn.Instance.Cals.Tbtit.Text
            TxtCalShopName.Text = UniDyn.Instance.Cals.TBShop.Text
            TxtCalContact.Text = UniDyn.Instance.Cals.TBCont.Text
            TxtCalGearRatio.Text = UniDyn.Instance.Cals.TBgr.Text
            TxtCalKm.Text = UniDyn.Instance.Cals.Lkm.Text
            TxtCalDt.Text = If(UniDyn.Instance.Cals.LDT.Text.Trim() = "DT:", "DT: -", UniDyn.Instance.Cals.LDT.Text)

            ' 2. Tab 2: Dyno Roller & Inertia
            TxtCalRollerDiam.Text = UniDyn.Instance.Cals.TBDiam.Text
            TxtCalDynoInert.Text = UniDyn.Instance.Cals.TBInert.Text
            TxtCalEngInert.Text = UniDyn.Instance.Cals.TBEngInert.Text
            TxtCalEquivInert.Text = UniDyn.Instance.Cals.LEngInertEquiv.Text
            TxtCalDynoType.Text = UniDyn.Instance.Cals.TBType.Text
            TxtCalMaxRpm.Text = UniDyn.Instance.Cals.TBMaxrpm.Text
            TxtCalMaxTorq.Text = UniDyn.Instance.Cals.TBMaxTorq.Text
            TxtCalAcelCtrl.Text = UniDyn.Instance.Cals.TBAC.Text
            TxtCalFrictOfs.Text = UniDyn.Instance.Cals.TBFofs.Text
            TxtCalFrictFact.Text = UniDyn.Instance.Cals.TBFfact.Text
            TxtCalFrictQuad.Text = UniDyn.Instance.Cals.TBFquad.Text

            ' 3. Tab 3: SAE Weather
            ChkUseSae.IsChecked = UniDyn.Instance.Cals.CBSAEComp.Checked
            TxtSaeCf.Text = UniDyn.Instance.Cals.LSAECF.Text
            TxtSaePress.Text = UniDyn.Instance.Cals.TBSAEP.Text
            TxtSaeTemp.Text = UniDyn.Instance.Cals.TBSAET.Text
            TxtSaeRh.Text = UniDyn.Instance.Cals.TBSAER.Text
            ChkSaeAuto.IsChecked = UniDyn.Instance.Cals.CBSAEAuto.Checked

            ' 4. Tab 4: Braking & Sensor Channels
            ChkRemoteBrake.IsChecked = UniDyn.Instance.Cals.CBRemote.Checked
            TxtRemoteChannel.Text = UniDyn.Instance.Cals.TBRch.Text
            RadBrakeLoad.IsChecked = UniDyn.Instance.Cals.RBLoad.Checked
            RadBrake2Point.IsChecked = UniDyn.Instance.Cals.RB2PS.Checked
            TxtBrakeLoadVal.Text = UniDyn.Instance.Cals.TBBLoad.Text
            ChkRampDown.IsChecked = UniDyn.Instance.Cals.CBRamp.Checked
            ChkCutoffStart.IsChecked = UniDyn.Instance.Cals.CBStart.Checked

            ' Channel ComboBox Initialization
            _isSwitchingChannel = True
            If Not _channelsInitialized Then
                CmbChannels.Items.Clear()
                For Each itm In UniDyn.Instance.Cals.ComboBox1.Items
                    CmbChannels.Items.Add(itm.ToString())
                Next
                _channelsInitialized = True
            End If

            Dim selIdx As Integer = Math.Max(0, Dial1Channel - 1)
            If selIdx < CmbChannels.Items.Count Then
                CmbChannels.SelectedIndex = selIdx
            Else
                CmbChannels.SelectedIndex = Math.Max(0, UniDyn.Instance.Cals.ComboBox1.SelectedIndex)
            End If
            _channelEdits.Clear()
            _currentChannelIndex = CmbChannels.SelectedIndex
            LoadCurrentChannelInputs()
            _isSwitchingChannel = False
        End If

        ModalCalOverlay.Visibility = Visibility.Visible
    End Sub

    Private Sub BtnCloseModal_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ModalCalOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub BtnCancelCal_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ModalCalOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub BtnSaveCal_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then
            ' Write Tab 1: Shop & Vehicle
            UniDyn.Instance.Cals.Tbtit.Text = TxtCalTitle.Text
            UniDyn.Instance.Cals.TBShop.Text = TxtCalShopName.Text
            UniDyn.Instance.Cals.TBCont.Text = TxtCalContact.Text
            UniDyn.Instance.Cals.TBgr.Text = TxtCalGearRatio.Text

            ' Write Tab 2: Roller & Inertia
            UniDyn.Instance.Cals.TBDiam.Text = TxtCalRollerDiam.Text
            UniDyn.Instance.Cals.TBInert.Text = TxtCalDynoInert.Text
            UniDyn.Instance.Cals.TBEngInert.Text = TxtCalEngInert.Text
            UniDyn.Instance.Cals.TBType.Text = TxtCalDynoType.Text
            UniDyn.Instance.Cals.TBMaxrpm.Text = TxtCalMaxRpm.Text
            UniDyn.Instance.Cals.TBMaxTorq.Text = TxtCalMaxTorq.Text
            UniDyn.Instance.Cals.TBAC.Text = TxtCalAcelCtrl.Text
            UniDyn.Instance.Cals.TBFofs.Text = TxtCalFrictOfs.Text
            UniDyn.Instance.Cals.TBFfact.Text = TxtCalFrictFact.Text
            UniDyn.Instance.Cals.TBFquad.Text = TxtCalFrictQuad.Text

            ' Write Tab 3: SAE Weather
            UniDyn.Instance.Cals.CBSAEComp.Checked = (ChkUseSae.IsChecked = True)
            UniDyn.Instance.Cals.TBSAEP.Text = TxtSaePress.Text
            UniDyn.Instance.Cals.TBSAET.Text = TxtSaeTemp.Text
            UniDyn.Instance.Cals.TBSAER.Text = TxtSaeRh.Text
            UniDyn.Instance.Cals.CBSAEAuto.Checked = (ChkSaeAuto.IsChecked = True)

            ' Write Tab 4: Braking
            UniDyn.Instance.Cals.CBRemote.Checked = (ChkRemoteBrake.IsChecked = True)
            UniDyn.Instance.Cals.TBRch.Text = TxtRemoteChannel.Text
            UniDyn.Instance.Cals.RBLoad.Checked = (RadBrakeLoad.IsChecked = True)
            UniDyn.Instance.Cals.RB2PS.Checked = (RadBrake2Point.IsChecked = True)
            UniDyn.Instance.Cals.TBBLoad.Text = TxtBrakeLoadVal.Text
            UniDyn.Instance.Cals.CBRamp.Checked = (ChkRampDown.IsChecked = True)
            UniDyn.Instance.Cals.CBStart.Checked = (ChkCutoffStart.IsChecked = True)

            ' Tulis semua channel yang diubah, kemudian set channel semasa untuk setCals
            SaveCurrentChannelInputs()
            For Each edit In _channelEdits
                UniDyn.Instance.SetChannelCal(edit.Key, edit.Value)
            Next
            _channelEdits.Clear()
            If _currentChannelIndex >= 0 Then UniDyn.Instance.SelectCalChannel(_currentChannelIndex + 1)

            ' Apply & Save calibrations in UniDyn
            UniDyn.Instance.ApplyCalsFromWpf()
            If UniDyn.Instance IsNot Nothing Then
                UniDyn.Instance.Gch(1) = Dial1Channel
                UniDyn.Instance.Gch(2) = Dial2Channel
            End If

            ' Rebuild Dashboard Dials with new scale / ticks / redlines
            RebuildAllDials()

            ' Update Dashboard shop banner
            RefreshBanner()
        End If

        ModalCalOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub CmbChannels_SelectionChanged(ByVal sender As Object, ByVal e As SelectionChangedEventArgs)
        If _channelsInitialized AndAlso Not _isSwitchingChannel AndAlso UniDyn.Instance IsNot Nothing AndAlso CmbChannels.SelectedIndex >= 0 Then
            _isSwitchingChannel = True
            SaveCurrentChannelInputs()
            _currentChannelIndex = CmbChannels.SelectedIndex
            LoadCurrentChannelInputs()
            _isSwitchingChannel = False
        End If
    End Sub

    ' Perubahan channel disimpan sementara di sini; hanya ditulis bila SET CALIBRATIONS (CANCEL buang)
    Private ReadOnly _channelEdits As New Dictionary(Of Integer, String())

    Private Function ChannelBoxes() As TextBox()
        Return New TextBox() {TxtChName, TxtChUnits, TxtChOffset, TxtChFactor, TxtChMin, TxtChA1, TxtChA2, TxtChMax, TxtChFilter, TxtChMajorTicks, TxtChMinorTicks, TxtChDecimals}
    End Function

    Private Sub LoadCurrentChannelInputs()
        If UniDyn.Instance Is Nothing OrElse _currentChannelIndex < 0 Then Return
        Dim ch As Integer = _currentChannelIndex + 1
        Dim v() As String = Nothing
        If Not _channelEdits.TryGetValue(ch, v) Then
            With UniDyn.Instance
                v = New String() {.alab(ch), .auni(ch), .aof(ch).ToString(), .Afact(ch).ToString(), .amin(ch).ToString(), .a1(ch).ToString(),
                                  .a2(ch).ToString(), .amax(ch).ToString(), .afilt(ch).ToString(), .amajtix(ch).ToString(), .amintix(ch).ToString(), .adec(ch)}
            End With
        End If
        Dim boxes = ChannelBoxes()
        For i As Integer = 0 To boxes.Length - 1
            boxes(i).Text = Convert.ToString(v(i))
        Next
    End Sub

    Private Sub SaveCurrentChannelInputs()
        If UniDyn.Instance Is Nothing OrElse _currentChannelIndex < 0 Then Return
        _channelEdits(_currentChannelIndex + 1) = ChannelBoxes().Select(Function(b) b.Text).ToArray()
    End Sub
    Private Sub TxtCalEngInert_TextChanged(ByVal sender As Object, ByVal e As TextChangedEventArgs)
        UpdateEquivInertia()
    End Sub

    Private Sub TxtCalGearRatio_TextChanged(ByVal sender As Object, ByVal e As TextChangedEventArgs)
        UpdateEquivInertia()
    End Sub

    Private Sub UpdateEquivInertia()
        If TxtCalEngInert Is Nothing OrElse TxtCalGearRatio Is Nothing OrElse TxtCalEquivInert Is Nothing Then Return
        Dim engInert As Double = 0.0
        Dim gr As Double = 0.0
        Double.TryParse(TxtCalEngInert.Text, engInert)
        Double.TryParse(TxtCalGearRatio.Text, gr)
        Dim equiv As Double = engInert * (gr ^ 2)
        TxtCalEquivInert.Text = (Math.Round(equiv * 1000.0) / 1000.0).ToString("F3")
    End Sub

    Private Sub TxtSae_TextChanged(ByVal sender As Object, ByVal e As TextChangedEventArgs)
        RecalculateSaeCf()
    End Sub

    Private Sub ChkUseSae_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        RecalculateSaeCf()
    End Sub

    Private Sub RecalculateSaeCf()
        If TxtSaePress Is Nothing OrElse TxtSaeTemp Is Nothing OrElse TxtSaeCf Is Nothing OrElse ChkUseSae Is Nothing Then Return
        If ChkUseSae.IsChecked <> True Then
            TxtSaeCf.Text = "100%"
            Return
        End If

        Dim p As Double = 0.0
        Dim t As Double = 0.0
        Double.TryParse(TxtSaePress.Text, p)
        Double.TryParse(TxtSaeTemp.Text, t)

        If p >= 95.0 AndAlso p <= 105.0 AndAlso t >= 15.0 AndAlso t <= 35.0 Then
            Dim cf As Double = 1.176 * ((99.0 / p) * ((t + 273.0) / 298.0) ^ 0.5) - 0.176
            TxtSaeCf.Text = (cf * 100.0).ToString("N1") & "%"
        Else
            TxtSaeCf.Text = "100%"
        End If
    End Sub

    Private Sub BtnAutoFrictWpf_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.Z_AutoFrict()
            TxtCalFrictOfs.Text = UniDyn.Instance.Cals.TBFofs.Text
            TxtCalFrictFact.Text = UniDyn.Instance.Cals.TBFfact.Text
            TxtCalFrictQuad.Text = UniDyn.Instance.Cals.TBFquad.Text

            If UniDyn.Instance.FACon Then
                ModalCalOverlay.Visibility = Visibility.Collapsed
            End If
        End If
    End Sub

    Private Sub BtnContCalsWpf_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.Cals.Button3.PerformClick()
            Try
                If UniDyn.Instance.contcals IsNot Nothing Then
                    UniDyn.Instance.contcals.TopMost = True
                    UniDyn.Instance.contcals.BringToFront()
                End If
            Catch
            End Try
        End If
    End Sub

    Protected Overrides Sub OnClosed(ByVal e As EventArgs)
        MyBase.OnClosed(e)
        Try
            If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.ExitFromWpf()
        Catch
        End Try
        Environment.Exit(0)   ' fallback jika Exit lama gagal (cth. USB tercabut)
    End Sub

    Private Sub ToggleFullscreen()
        If Me.WindowStyle = WindowStyle.None Then
            Me.WindowStyle = WindowStyle.SingleBorderWindow
            Me.WindowState = WindowState.Maximized
        Else
            Me.WindowStyle = WindowStyle.None
            Me.WindowState = WindowState.Maximized
        End If
    End Sub

    ' Banner papar nama kedai (Calibrations > Shop Name), macam mockup. Mesej status tak masuk sini.
    Private Sub RefreshBanner()
        If UniDyn.Instance Is Nothing OrElse TxtBannerTitle Is Nothing Then Return
        Dim name As String = UniDyn.Instance.ShopName
        name = If(String.IsNullOrWhiteSpace(name), "YOUR NAME HERE", name.Trim().ToUpper())
        If TxtBannerTitle.Text <> name Then TxtBannerTitle.Text = name
    End Sub

    Public Sub UpdateOnlineStatus()
        If BtnOnline Is Nothing Then Return
        Dim isOnline As Boolean = False
        If UniDyn.Instance IsNot Nothing Then
            isOnline = UniDyn.Instance.CheckComConnected()
        End If
        If isOnline Then
            BtnOnline.Content = "ONLINE (" & UniDyn.Instance.COMport.PortName & ")"
            BtnOnline.ToolTip = "Controller connected"
            BtnOnline.Background = New SolidColorBrush(Color.FromRgb(10, 40, 25))
            BtnOnline.Foreground = New SolidColorBrush(Color.FromRgb(0, 255, 136))
            BtnOnline.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 255, 136))
        Else
            BtnOnline.Content = "OFFLINE"
            BtnOnline.ToolTip = "NO Coms with Controller. Power on, connect and click OFFLINE button"
            BtnOnline.Background = New SolidColorBrush(Color.FromRgb(35, 10, 10))
            BtnOnline.Foreground = New SolidColorBrush(Color.FromRgb(255, 70, 70))
            BtnOnline.BorderBrush = New SolidColorBrush(Color.FromRgb(255, 70, 70))
        End If
    End Sub

    ' ================= LOAD MODE (guna fungsi lama dalam UniDyn) =================
    Private Sub StartLoadPanel()
        RefreshLoadPanel()
        _loadReady = True
        If _loadTimer Is Nothing Then
            _loadTimer = New System.Windows.Threading.DispatcherTimer()
            _loadTimer.Interval = TimeSpan.FromMilliseconds(250)
            AddHandler _loadTimer.Tick, Sub(s, a) RefreshLoadPanel()
            _loadTimer.Start()
        End If
    End Sub

    ' Paparan ikut keadaan sebenar program lama (termasuk butang remote)
    Private Sub RefreshRpmButtons()
        Dim rpmMode As Integer = UniDyn.Instance.WpfRpmMode
        For Each btn As Button In New Button() {BtnRefGr, BtnRefEng, BtnRefDyno}
            SetActiveStyle(btn, CInt(btn.Tag.ToString()) = rpmMode)
        Next
    End Sub

    Private Sub BtnRpmRef_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.SelectRpmModeFromWpf(CInt(CType(sender, Button).Tag.ToString()))
        RefreshLoadPanel()
    End Sub

    Private Sub SetActiveStyle(ByVal btn As Button, ByVal active As Boolean)
        Dim wanted = CType(FindResource(If(active, "ActiveCyanButton", "DynoButton")), Style)
        If btn.Style IsNot wanted Then btn.Style = wanted
    End Sub

    Private Sub RefreshAutoButtons()
        SetActiveStyle(BtnTuneAsst, UniDyn.Instance.WpfTuneAssistOn)
        SetActiveStyle(BtnInstagraf, UniDyn.Instance.WpfInstagrafOn)
        SetActiveStyle(BtnAutoLoad, UniDyn.Instance.WpfAutoLoadOn)
        Dim runText As String = "RUN: " & UniDyn.Instance.WpfRunNumber.ToString()
        If Not runText.Equals(BtnRunNo.Content) Then BtnRunNo.Content = runText
    End Sub

    Private Sub BtnTuneAsst_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.ToggleTuneAssistFromWpf()
        RefreshLoadPanel()
    End Sub

    Private Sub BtnInstagraf_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.ToggleInstagrafFromWpf()
        RefreshLoadPanel()
    End Sub

    Private Sub BtnAutoLoad_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.ToggleAutoLoadFromWpf()
        RefreshLoadPanel()
    End Sub

    Private Sub BtnRunNo_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.ResetRunFromWpf()
        RefreshLoadPanel()
    End Sub

    ' ================= ECU / OBD (skrin XAML, enjin FOBD lama) =================
    Private _obdForm As FOBD = Nothing
    Private _obdTimer As System.Windows.Threading.DispatcherTimer = Nothing

    Private Function ObdChecks() As CheckBox()
        Return New CheckBox() {ChkObd1, ChkObd2, ChkObd3, ChkObd4, ChkObd5, ChkObd6, ChkObd7, ChkObd8, ChkObd9, ChkObd10, ChkObd11, ChkObd12}
    End Function

    Private Function ObdFormChecks() As System.Windows.Forms.CheckBox()
        Return New System.Windows.Forms.CheckBox() {_obdForm.CB1, _obdForm.CB2, _obdForm.CB3, _obdForm.CB4, _obdForm.CB5, _obdForm.CB6, _obdForm.CB7, _obdForm.CB8, _obdForm.CB9, _obdForm.CB10, _obdForm.CB11, _obdForm.CB12}
    End Function

    Private Sub BtnEcuObd_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        Try
            _obdForm = UniDyn.Instance.PrepareObdFromWpf()
        Catch ex As Exception
            MessageBox.Show("Could not open ECU / OBD: " & ex.Message, "ECU / OBD")
            Return
        End Try

        TxtObdPort.Text = _obdForm.TBport.Text
        TxtObdBaud.Text = _obdForm.TBBaud.Text
        BtnObdParity.Content = _obdForm.Bpar.Text
        TxtObdInitText.Text = _obdForm.TBInitT.Text
        TxtObdInitBytes.Text = _obdForm.TBinitB.Text
        RadObdEcu.IsChecked = _obdForm.RBECU.Checked
        RadObdObd.IsChecked = Not _obdForm.RBECU.Checked
        TxtObdSend.Text = _obdForm.TBSend.Text
        TxtObdPingText.Text = _obdForm.TBPngT.Text
        TxtObdPingBytes.Text = _obdForm.TBPngB.Text
        TxtObdMaxRate.Text = _obdForm.TBMaxPR.Text
        TxtObdBytes.Text = _obdForm.TBBytes.Text
        ChkObdRepeat.IsChecked = _obdForm.CBRep.Checked
        ChkObdSlow.IsChecked = _obdForm.CBSlow.Checked
        Dim ui = ObdChecks()
        Dim old = ObdFormChecks()
        For i As Integer = 0 To 11
            ui(i).IsChecked = old(i).Checked
        Next

        If _obdTimer Is Nothing Then
            _obdTimer = New System.Windows.Threading.DispatcherTimer() With {.Interval = TimeSpan.FromMilliseconds(300)}
            AddHandler _obdTimer.Tick, Sub() RefreshObdStatus()
        End If
        RefreshObdStatus()
        _obdTimer.Start()
        ModalObdOverlay.Visibility = Visibility.Visible
    End Sub

    Private Sub PushObdValues()
        _obdForm.TBport.Text = TxtObdPort.Text
        _obdForm.TBBaud.Text = TxtObdBaud.Text
        _obdForm.Bpar.Text = BtnObdParity.Content.ToString()
        _obdForm.TBInitT.Text = TxtObdInitText.Text
        _obdForm.TBinitB.Text = TxtObdInitBytes.Text
        _obdForm.RBECU.Checked = (RadObdEcu.IsChecked = True)
        _obdForm.RBOBD.Checked = Not (RadObdEcu.IsChecked = True)
        _obdForm.TBSend.Text = TxtObdSend.Text
        _obdForm.TBPngT.Text = TxtObdPingText.Text
        _obdForm.TBPngB.Text = TxtObdPingBytes.Text
        _obdForm.TBMaxPR.Text = TxtObdMaxRate.Text
        _obdForm.TBBytes.Text = TxtObdBytes.Text
        _obdForm.CBRep.Checked = (ChkObdRepeat.IsChecked = True)
        _obdForm.CBSlow.Checked = (ChkObdSlow.IsChecked = True)
        Dim ui = ObdChecks()
        Dim old = ObdFormChecks()
        For i As Integer = 0 To 11
            old(i).Checked = (ui(i).IsChecked = True)
        Next
    End Sub

    Private Sub RefreshObdStatus()
        If _obdForm Is Nothing Then Return
        TxtObdPorts.Text = _obdForm.LPorts.Text
        TxtObdStatus.Text = _obdForm.Lverified.Text
        TxtObdOut.Text = _obdForm.Lout.Text
        BtnObdOpen.Content = _obdForm.Bopen.Text
    End Sub

    Private Sub RunObd(ByVal work As Action)
        If _obdForm Is Nothing Then Return
        Try
            PushObdValues()
            work()
        Catch ex As Exception
            MessageBox.Show("ECU / OBD: " & ex.Message, "ECU / OBD")
        End Try
        RefreshObdStatus()
    End Sub

    Private Function ObdPortIsOpen() As Boolean
        If _obdForm IsNot Nothing AndAlso _obdForm.Bopen.Text = "CLOSE PORT" Then Return True
        MessageBox.Show("Open the OBD port first.", "ECU / OBD")
        Return False
    End Function

    Private Sub BtnObdOpen_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If _obdForm Is Nothing Then Return
        Dim wasOpen As Boolean = (_obdForm.Bopen.Text = "CLOSE PORT")
        RunObd(Sub() _obdForm.WpfOpenPort())
        If wasOpen Then                      ' macam lama: lepas tutup port, skrin OBD ditutup
            _obdForm.Bopen.Text = "OPEN PORT"
            CloseObdModal()
        End If
    End Sub

    Private Sub BtnObdParity_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim order As String = "NEOMS"
        Dim i As Integer = order.IndexOf(BtnObdParity.Content.ToString(), StringComparison.Ordinal)
        BtnObdParity.Content = order((i + 1) Mod order.Length).ToString()
    End Sub

    Private Sub BtnObdSet_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        RunObd(Sub() _obdForm.WpfSet())
    End Sub

    Private Sub BtnObdSend_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If ObdPortIsOpen() Then RunObd(Sub() _obdForm.WpfSendNow())
    End Sub

    Private Sub BtnObdCheck_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If ObdPortIsOpen() Then RunObd(Sub() _obdForm.WpfCheckCodes())
    End Sub

    Private Sub BtnObdClear_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If ObdPortIsOpen() Then RunObd(Sub() _obdForm.WpfClearCodes())
    End Sub

    Private Sub BtnObdExit_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseObdModal()
    End Sub

    Private Sub CloseObdModal()
        If _obdTimer IsNot Nothing Then _obdTimer.Stop()
        ModalObdOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub RefreshLoadPanel()
        If UniDyn.Instance Is Nothing Then Return
        Dim mode As Integer = UniDyn.Instance.WpfLoadMode
        If mode <> 0 Then _loadPanelMode = mode

        RefreshRpmButtons()
        RefreshAutoButtons()

        SetLoadModeStyle(BtnModeManual, mode = 1)
        SetLoadModeStyle(BtnModeSpeed, mode = 2)
        SetLoadModeStyle(BtnMode2Point, mode = 3)
        SetLoadModeStyle(BtnModeAccel, mode = 4)

        PanelManual.Visibility = If(_loadPanelMode = 1, Visibility.Visible, Visibility.Collapsed)
        PanelSpeed.Visibility = If(_loadPanelMode = 2, Visibility.Visible, Visibility.Collapsed)
        Panel2Point.Visibility = If(_loadPanelMode = 3, Visibility.Visible, Visibility.Collapsed)
        PanelAccel.Visibility = If(_loadPanelMode = 4, Visibility.Visible, Visibility.Collapsed)

        If UniDyn.Instance.WpfBrakeOn Then
            BtnBrake.Background = Brushes.Red
            BtnBrake.Foreground = Brushes.White
        Else
            BtnBrake.ClearValue(Control.BackgroundProperty)
            BtnBrake.ClearValue(Control.ForegroundProperty)
        End If
        RefreshInertiaPanel()

        Dim status As String = UniDyn.Instance.WpfLoadStatus
        If String.IsNullOrWhiteSpace(status) Then status = "SELECT LOAD MODE"
        If Not UniDyn.Instance.CheckComConnected() Then status &= "  (OFFLINE)"
        ' Progress friction autocal dulu keluar kat tagline, sekarang tunjuk kat header ni
        If UniDyn.Instance.FACon Then status = UniDyn.Instance.LTagline.Text
        If HeaderLoadMode.Text <> status Then HeaderLoadMode.Text = status

        _refreshingLoad = True
        For Each box As TextBox In New TextBox() {TxtManLoad, TxtTargetRpm, TxtAccRpm1, TxtAccRpm2, TxtAccTime, TxtAccLoad, Txt2pRpm1, Txt2pRpm2, Txt2pLoad1, Txt2pLoad2, TxtInertiaRpm1, TxtInertiaRpm2}
            If _editedLoadBoxes.Contains(box) Then Continue For      ' jangan tindih nilai yang sedang ditaip
            Dim value As String = UniDyn.Instance.GetLoadValueFromWpf(CStr(box.Tag))
            If box.Text <> value Then box.Text = value
        Next
        _refreshingLoad = False
    End Sub

    ' ================= DISPLAY: INERTIA / LOADED =================
    Private Const INERTIA_RPM_STEP As Double = 500.0

    ' INERTIA: tunjuk panel 2-point ringkas sahaja. LOADED: 4 load mode + BRAKE macam biasa.
    Private Sub RefreshInertiaPanel()
        Dim inertia As Boolean = UniDyn.Instance.WpfInertiaMode
        PanelInertia.Visibility = If(inertia, Visibility.Visible, Visibility.Collapsed)
        GridModeButtons.Visibility = If(inertia, Visibility.Collapsed, Visibility.Visible)
        GridModeValues.Visibility = If(inertia, Visibility.Collapsed, Visibility.Visible)
        ' Atas graf: INERTIA tunjuk MAX Hp/Nm sahaja (tanpa ENG TORQ dan LOAD)
        GridTopReadouts.Visibility = If(inertia, Visibility.Collapsed, Visibility.Visible)
        PanelTopMaxInertia.Visibility = If(inertia, Visibility.Visible, Visibility.Collapsed)
        SetActiveStyle(BtnDisplayInertia, inertia)
        SetActiveStyle(BtnDisplayLoaded, Not inertia)
        If Not inertia Then Return

        Dim armed As Boolean = (UniDyn.Instance.WpfLoadMode = 3)
        BtnInertiaOn.Content = If(armed, "ON", "OFF")
        SetLoadModeStyle(BtnInertiaOn, armed)
        TxtInertiaRpmLabel.Text = If(UniDyn.Instance.WpfRpmMode = 1, "DYNO RPM", "ENGINE RPM")
        ' BRAKE hanya muncul kalau brek sedang aktif (cth: dari remote), supaya boleh dilepaskan
        BtnBrakeInertia.Visibility = If(UniDyn.Instance.WpfBrakeOn, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub BtnDisplayInertia_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.SetInertiaModeFromWpf(True)
        RefreshLoadPanel()
    End Sub

    Private Sub BtnDisplayLoaded_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.SetInertiaModeFromWpf(False)
        RefreshLoadPanel()
    End Sub

    Private Sub BtnInertiaOn_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        If UniDyn.Instance.WpfLoadMode <> 3 Then
            Dim startRpm, stopRpm As Double
            Double.TryParse(UniDyn.Instance.GetLoadValueFromWpf("rpm1"), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, startRpm)
            Double.TryParse(UniDyn.Instance.GetLoadValueFromWpf("rpm2"), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, stopRpm)
            If startRpm <= 0 OrElse stopRpm <= startRpm Then
                MessageBox.Show("Set START and STOP RPM first. STOP must be higher than START.", "Inertia Run")
                Return
            End If
        End If
        UniDyn.Instance.ToggleInertiaArmFromWpf()
        RefreshLoadPanel()
    End Sub

    ' Butang - / + pada START / STOP. Tag = "rpm1:-1", "rpm2:1" dan seterusnya.
    Private Sub BtnInertiaStep_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        Dim parts As String() = CStr(CType(sender, Button).Tag).Split(":"c)
        Dim cur As Double
        Double.TryParse(UniDyn.Instance.GetLoadValueFromWpf(parts(0)), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, cur)
        UniDyn.Instance.SetLoadValueFromWpf(parts(0), Math.Max(0.0, cur + Integer.Parse(parts(1)) * INERTIA_RPM_STEP))
        RefreshLoadPanel()
    End Sub

    Private Sub SetLoadModeStyle(ByVal btn As Button, ByVal active As Boolean)
        Dim wanted As Style = CType(FindResource(If(active, "ActiveCyanButton", "YellowBorderButton")), Style)
        If btn.Style IsNot wanted Then btn.Style = wanted
    End Sub

    Private Sub BtnLoadMode_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance Is Nothing Then Return
        UniDyn.Instance.SelectLoadModeFromWpf(CInt(CType(sender, Button).Tag))
        RefreshLoadPanel()
    End Sub

    Private Sub LoadBox_TextChanged(ByVal sender As Object, ByVal e As TextChangedEventArgs)
        If _loadReady AndAlso Not _refreshingLoad Then _editedLoadBoxes.Add(CType(sender, TextBox))
    End Sub

    Private Sub LoadBox_LostFocus(ByVal sender As Object, ByVal e As KeyboardFocusChangedEventArgs)
        CommitLoadBox(CType(sender, TextBox))
    End Sub

    Private Sub LoadBox_KeyDown(ByVal sender As Object, ByVal e As KeyEventArgs)
        If e.Key = Key.Enter Then
            CommitLoadBox(CType(sender, TextBox))
            e.Handled = True
        End If
    End Sub

    ' Hantar nilai yang ditaip (Enter atau keluar dari kotak)
    Private Sub CommitLoadBox(ByVal box As TextBox)
        If UniDyn.Instance Is Nothing OrElse Not _editedLoadBoxes.Remove(box) Then Return
        Dim value As Double
        If Double.TryParse(box.Text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, value) Then
            UniDyn.Instance.SetLoadValueFromWpf(CStr(box.Tag), value)
        End If
        RefreshLoadPanel()
    End Sub

    Private Sub BtnRpmMinus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.StepSpeedFromWpf(False)
        RefreshLoadPanel()
    End Sub

    Private Sub BtnRpmPlus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.StepSpeedFromWpf(True)
        RefreshLoadPanel()
    End Sub

    Private Sub BtnManMinus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.StepManualLoadFromWpf(False)
        RefreshLoadPanel()
    End Sub

    Private Sub BtnManPlus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.StepManualLoadFromWpf(True)
        RefreshLoadPanel()
    End Sub

    Private Sub BtnManZero_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.ZeroManualLoadFromWpf()
        RefreshLoadPanel()
    End Sub

    Private Sub BtnBrake_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.ToggleBrakeFromWpf()
        RefreshLoadPanel()
    End Sub

    ' Quick TARE button
    Private Sub BtnTare_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        TxtTorq.Text = "0.0"
        TxtTopHp.Text = "0.0"
        TxtLoad.Text = "0"
        ClearChartCurves()
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.TriggerTare()
        End If
        BtnTare.Content = "TARED"
        Dim t As New System.Threading.Timer(Sub()
                                                Dispatcher.Invoke(Sub() BtnTare.Content = "TARE")
                                            End Sub, Nothing, 1200, System.Threading.Timeout.Infinite)
    End Sub

    ' ================= MODERN GEAR RATIO MODAL =================
    Private _gearRatioTimer As System.Windows.Threading.DispatcherTimer = Nothing

    Public ReadOnly Property IsGearRatioModalOpen As Boolean
        Get
            Return ModalGearRatioOverlay IsNot Nothing AndAlso ModalGearRatioOverlay.Visibility = Visibility.Visible
        End Get
    End Property

    Public Sub OpenCalibrationsModal()
        ShowCalibrationModal()
    End Sub

    Public Sub CloseCalibrationsModal()
        ModalCalOverlay.Visibility = Visibility.Collapsed
    End Sub

    Public Sub OpenGearRatioModal()
        ' Initialize selection matching legacy UniDyn.vb line 3725-3727
        RadGr4000.IsChecked = True
        If DefineGlobals.speed2 > 500 And DefineGlobals.Speed1 > 50 Then
            RadGrRpm2.IsChecked = True
        End If
        Dim curGr As Double = DefineGlobals.gr
        If UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.ActiveGearRatio > 0 Then curGr = UniDyn.Instance.ActiveGearRatio
        If curGr <= 0 Then curGr = 4.0
        TxtGrCustomRatio.Text = Math.Round(curGr, 2).ToString("0.00")

        ModalGearRatioOverlay.Visibility = Visibility.Visible

        If _gearRatioTimer Is Nothing Then
            _gearRatioTimer = New System.Windows.Threading.DispatcherTimer()
            _gearRatioTimer.Interval = TimeSpan.FromMilliseconds(50)
            AddHandler _gearRatioTimer.Tick, AddressOf GearRatioTimer_Tick
        End If
        _gearRatioTimer.Start()
        UpdateGearRatioTelemetry()
    End Sub

    Public Sub CloseGearRatioModal()
        ModalGearRatioOverlay.Visibility = Visibility.Collapsed
        If _gearRatioTimer IsNot Nothing Then
            _gearRatioTimer.Stop()
        End If
    End Sub

    Private Sub GearRatioTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        UpdateGearRatioTelemetry()
    End Sub

    Private Sub GrRadio_Checked(ByVal sender As Object, ByVal e As RoutedEventArgs)
        UpdateGearRatioTelemetry()
    End Sub

    Private Sub TxtGrCustomRatio_TextChanged(ByVal sender As Object, ByVal e As TextChangedEventArgs)
        UpdateGearRatioTelemetry()
    End Sub

    Private Sub BtnRatio_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        OpenGearRatioModal()
    End Sub

    Private Sub BtnCloseGearRatio_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseGearRatioModal()
    End Sub

    Private Sub UpdateGearRatioTelemetry()
        If ModalGearRatioOverlay Is Nothing OrElse ModalGearRatioOverlay.Visibility <> Visibility.Visible Then Return

        Dim sp1 As Double = DefineGlobals.Speed1
        Dim spC2 As Double = DefineGlobals.speedC2

        ' 1. User Defined Custom Ratio -> Calculate RPM = speed1 * Val(TBFact.Text)
        Dim customFact As Double = 0
        If Double.TryParse(TxtGrCustomRatio.Text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, customFact) OrElse
           Double.TryParse(TxtGrCustomRatio.Text, customFact) Then
            TxtGrCalculatedRpm.Text = Math.Floor(sp1 * customFact).ToString("0")
        Else
            TxtGrCalculatedRpm.Text = "0"
        End If

        ' 2. Target Engine RPM -> Calculate Ratio: Int(TargetRPM * 100 / Speed1) / 100
        If sp1 > 1 Then
            Dim targetRpm As Double = 4000.0
            If RadGr500.IsChecked = True Then targetRpm = 500.0
            If RadGr1000.IsChecked = True Then targetRpm = 1000.0
            If RadGr2000.IsChecked = True Then targetRpm = 2000.0
            If RadGr4000.IsChecked = True Then targetRpm = 4000.0
            If RadGr6000.IsChecked = True Then targetRpm = 6000.0
            If RadGr8000.IsChecked = True Then targetRpm = 8000.0

            Dim rat As Double = Math.Floor((targetRpm * 100.0) / sp1) / 100.0
            TxtGrTargetRatio.Text = rat.ToString("0.00")
        Else
            TxtGrTargetRatio.Text = "0.00"
        End If

        ' 3. Current RPM2 -> live clamp RPM & ratio: Int(speedC2 * 100 / speed1) / 100
        If spC2 <> 0 Then
            TxtGrRpm2Val.Text = Math.Floor(spC2).ToString("0")
            If sp1 <> 0 Then
                Dim f2 As Double = Math.Floor((spC2 * 100.0) / sp1) / 100.0
                TxtGrRpm2Ratio.Text = f2.ToString("0.00")
            Else
                TxtGrRpm2Ratio.Text = "0.00"
            End If
        Else
            TxtGrRpm2Val.Text = "0"
            TxtGrRpm2Ratio.Text = "0.00"
        End If
    End Sub

    Private Sub BtnGrSet_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim sp1 As Double = DefineGlobals.Speed1
        If sp1 < 1 Then sp1 = 1

        Dim selectedGr As Double = 1.0

        If RadGr500.IsChecked = True Then selectedGr = 500.0 / sp1
        If RadGr1000.IsChecked = True Then selectedGr = 1000.0 / sp1
        If RadGr2000.IsChecked = True Then selectedGr = 2000.0 / sp1
        If RadGr4000.IsChecked = True Then selectedGr = 4000.0 / sp1
        If RadGr6000.IsChecked = True Then selectedGr = 6000.0 / sp1
        If RadGr8000.IsChecked = True Then selectedGr = 8000.0 / sp1

        If RadGrCustom.IsChecked = True Then
            Dim customVal As Double = 0
            If Double.TryParse(TxtGrCustomRatio.Text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, customVal) OrElse
               Double.TryParse(TxtGrCustomRatio.Text, customVal) Then
                selectedGr = customVal
            End If
        End If

        If RadGrRpm2.IsChecked = True Then
            Dim rpm2Val As Double = 0
            If Double.TryParse(TxtGrRpm2Ratio.Text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, rpm2Val) OrElse
               Double.TryParse(TxtGrRpm2Ratio.Text, rpm2Val) Then
                selectedGr = rpm2Val
            End If
        End If

        ' Legacy formula: GR = Int(grs * 100) / 100
        Dim finalGr As Double = Math.Floor(selectedGr * 100.0) / 100.0

        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.ApplyGearRatio(finalGr)
        Else
            DefineGlobals.gr = finalGr
        End If

        If TxtCalGearRatio IsNot Nothing Then
            TxtCalGearRatio.Text = finalGr.ToString("0.00")
        End If

        BtnRatio.Content = "RATIO: " & finalGr.ToString("0.00")
        CloseGearRatioModal()
    End Sub

    ' FAN CONTROL: tunjuk / sorok slider kipas. Sorok slider TIDAK ubah output kipas.
    Private Sub BtnFan_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        BorderAtpsControl.Visibility = If(BorderAtpsControl.Visibility = Visibility.Visible, Visibility.Hidden, Visibility.Visible)
    End Sub

    ''' <summary>
    ''' Menerima data sebenar dari kabel USB/Serial mesin Dyno (daripada Sub main di UniDyn.vb)
    ''' </summary>
    Public Sub UpdateFromRealDyno(ByVal rpm As Double, ByVal speedKmh As Double, ByVal hp As Double, ByVal torq As Double, ByVal loadPct As Double, Optional ByVal tps As Double = 0, Optional ByVal temp As Double = 0, Optional ByVal afr1 As Double = 0, Optional ByVal afr2 As Double = 0)
        RefreshBanner()
        HandleLivePull(rpm, hp, torq)

        ' 1. Needle Dial 1 (Left)
        Dim val1 As Double = GetLiveChannelValue(Dial1Channel, rpm, speedKmh, hp, torq, loadPct)
        Dim min1 As Double = GetChannelMin(Dial1Channel, 0.0)     ' sama dengan BuildDial
        Dim max1 As Double = GetChannelMax(Dial1Channel, 15000.0)
        If max1 <= min1 Then max1 = min1 + 100.0
        Dim range1 As Double = Math.Max(1.0, max1 - min1)
        Dim frac1 As Double = Math.Min(Math.Max((val1 - min1) / range1, 0.0), 1.0)
        Dim angle1 As Double = -135.0 + (frac1 * 270.0)
        RpmNeedleTransform.Angle = angle1
        TxtDigitalRpm.Text = FormatChannelValue(val1, Dial1Channel)
        TxtTopRpmDyno.Text = Math.Round(If(IsReplaying(), rpm, a(1))).ToString()     ' sentiasa RPM dyno

        ' 2. Needle Dial 2 (Right)
        Dim val2 As Double = GetLiveChannelValue(Dial2Channel, rpm, speedKmh, hp, torq, loadPct)
        Dim min2 As Double = GetChannelMin(Dial2Channel, 0.0)
        Dim max2 As Double = GetChannelMax(Dial2Channel, 240.0)
        If max2 <= min2 Then max2 = min2 + 100.0
        Dim range2 As Double = Math.Max(1.0, max2 - min2)
        Dim frac2 As Double = Math.Min(Math.Max((val2 - min2) / range2, 0.0), 1.0)
        Dim angle2 As Double = -135.0 + (frac2 * 270.0)
        SpeedNeedleTransform.Angle = angle2
        TxtDigitalSpeed.Text = FormatChannelValue(val2, Dial2Channel)

        ' 3. Telemetry HP, Torque, Load
        TxtTopHp.Text = Math.Round(hp, 1).ToString("F1")
        TxtTorq.Text = Math.Round(torq, 1).ToString("F1")
        TxtLoad.Text = Math.Round(loadPct).ToString()

        ' Max hold update
        Dim curMaxHp As Double = 0
        Double.TryParse(TxtMaxHp.Text, curMaxHp)
        If hp > curMaxHp Then TxtMaxHp.Text = Math.Round(hp, 1).ToString("F1")

        Dim curMaxNm As Double = 0
        Double.TryParse(TxtMaxNm.Text, curMaxNm)
        If torq > curMaxNm Then TxtMaxNm.Text = Math.Round(torq, 1).ToString("F1")

        ' Aux Sensors
        TxtTps.Text = Math.Round(tps).ToString()
        If temp > 0 Then TxtTemp.Text = Math.Round(temp).ToString()

        UpdateSensorReadouts(afr1, afr2)

        ' Update Gear Ratio modal telemetry if open
        If ModalGearRatioOverlay IsNot Nothing AndAlso ModalGearRatioOverlay.Visibility = Visibility.Visible Then
            UpdateGearRatioTelemetry()
        End If
    End Sub

    Private Function IsReplaying() As Boolean
        Return _playbackTimer IsNot Nothing AndAlso _playbackTimer.IsEnabled
    End Function

    ' AFR / IAT / MAP / Volt: ambil channel ikut NAMA channel dalam Calibrations
    Private Sub UpdateSensorReadouts(ByVal replayAfr1 As Double, ByVal replayAfr2 As Double)
        Dim replay As Boolean = IsReplaying()
        ShowAfr(TxtAfr1, TrackAfr1, BarAfr1, If(replay, 0, FindChannel("\bAFR\b", 1)), replayAfr1)
        ShowAfr(TxtAfr2, TrackAfr2, BarAfr2, If(replay, 0, FindChannel("\bAFR\b", 2)), replayAfr2)
        ShowSensor(TxtIat, If(replay, 0, FindChannel("\bIAT\b", 1)))
        ShowSensor(TxtMap, If(replay, 0, FindChannel("\bMAP\b", 1)))
        ShowSensor(TxtVolt, If(replay, 0, FindChannel("\b(VOLT|VOLTS|VOLTAGE|VBAT|BATT)\b", 1)))
    End Sub

    Private Function FindChannel(ByVal pattern As String, ByVal nth As Integer) As Integer
        If UniDyn.Instance Is Nothing OrElse Not UniDyn.Instance.CheckComConnected() Then Return 0
        Dim found As Integer = 0
        For ch As Integer = 10 To 28        ' analog dan ECU/OBD
            Dim channelName As String = UniDyn.Instance.alab(ch)
            If channelName IsNot Nothing AndAlso System.Text.RegularExpressions.Regex.IsMatch(channelName, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase) Then
                found += 1
                If found = nth Then Return ch
            End If
        Next
        Return 0
    End Function

    Private Sub ShowSensor(ByVal box As TextBlock, ByVal ch As Integer)
        box.Text = If(ch > 0, FormatChannelValue(a(ch), ch), "--")
    End Sub

    Private Sub ShowAfr(ByVal box As TextBlock, ByVal track As Border, ByVal bar As Border, ByVal ch As Integer, ByVal replayValue As Double)
        Dim value As Double = replayValue
        Dim low As Double = 8.0
        Dim high As Double = 23.0
        If ch > 0 Then
            value = a(ch)
            low = GetChannelMin(ch, low)
            high = GetChannelMax(ch, high)
        End If

        If ch = 0 AndAlso value <= 0 Then
            box.Text = "--"
            bar.Width = 0
            Return
        End If

        box.Text = value.ToString("F1")
        bar.Width = track.ActualWidth * Math.Min(Math.Max((value - low) / Math.Max(0.1, high - low), 0.0), 1.0)
        If value > 13.5 Then
            box.Foreground = New SolidColorBrush(Color.FromRgb(255, 40, 40))
        ElseIf value >= 12.2 AndAlso value <= 13.2 Then
            box.Foreground = New SolidColorBrush(Color.FromRgb(0, 255, 136))
        Else
            box.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
        End If
    End Sub

    Private Function GetLiveChannelValue(ByVal ch As Integer, ByVal defRpm As Double, ByVal defSpeed As Double, ByVal defHp As Double, ByVal defTorq As Double, ByVal defLoad As Double) As Double
        ' Data live: channel yang dipilih, walaupun nilainya 0
        If Not IsReplaying() AndAlso ch >= 1 AndAlso ch <= 50 Then Return a(ch)

        Select Case ch
            Case 1, 2, 3
                Return defRpm
            Case 4, 5, 6
                Return defTorq
            Case 7, 8
                Return defHp
            Case 9
                Return defLoad
            Case 14, 15
                Return defSpeed
            Case Else
                Return defRpm
        End Select
    End Function

    Private Function GetChannelMin(ByVal ch As Integer, ByVal defaultMin As Double) As Double
        If UniDyn.Instance IsNot Nothing AndAlso ch >= 1 AndAlso ch <= 50 Then
            Return UniDyn.Instance.amin(ch)
        End If
        Return defaultMin
    End Function

    Private Function GetChannelMax(ByVal ch As Integer, ByVal defaultMax As Double) As Double
        If UniDyn.Instance IsNot Nothing AndAlso ch >= 1 AndAlso ch <= 50 Then
            Dim m As Double = UniDyn.Instance.amax(ch)
            If m > UniDyn.Instance.amin(ch) Then Return m
        End If
        Return defaultMax
    End Function

    Private Function FormatChannelValue(ByVal val As Double, ByVal ch As Integer) As String
        Dim dec As String = "N0"
        If UniDyn.Instance IsNot Nothing AndAlso ch >= 1 AndAlso ch <= 50 Then
            dec = UniDyn.Instance.adec(ch)
        End If

        If dec.StartsWith("N1", StringComparison.OrdinalIgnoreCase) OrElse dec.StartsWith("F1", StringComparison.OrdinalIgnoreCase) Then
            Return val.ToString("F1")
        ElseIf dec.StartsWith("N2", StringComparison.OrdinalIgnoreCase) OrElse dec.StartsWith("F2", StringComparison.OrdinalIgnoreCase) Then
            Return val.ToString("F2")
        Else
            Return Math.Round(val).ToString()
        End If
    End Function

    Private Sub Dial1_Click(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        ShowGaugeMenu(True, e.GetPosition(CType(GaugeMenuOverlay.Parent, UIElement)))
    End Sub

    Private Sub Dial2_Click(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        ShowGaugeMenu(False, e.GetPosition(CType(GaugeMenuOverlay.Parent, UIElement)))
    End Sub

    ' Saluran mod pantas Tolok Kanan: Speed (KM/H) vs Total Torque (NM)
    Public Const RightGaugeSpeedChannel As Integer = 15   ' Linear Speed
    Public Const RightGaugeTorqueChannel As Integer = 5   ' Total Dyno Torque

    ''' <summary>
    ''' Tukar saluran Tolok Kanan, simpan ke config dan lukis semula muka tolok.
    ''' </summary>
    Public Sub SetRightGaugeChannel(ByVal ch As Integer)
        Dial2Channel = ch
        SaveDialChannel("Dial2Channel", ch)
        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.Gch(2) = Dial2Channel
        BuildSpeedDial()
        UpdateTelemetry(0)
    End Sub

    ''' <summary>
    ''' Toggle pantas Tolok Kanan antara Speed (KM/H) dan Total Torque (NM).
    ''' Saluran lain (custom) akan kembali ke Speed.
    ''' </summary>
    Public Sub ToggleRightGaugeMode()
        SetRightGaugeChannel(If(Dial2Channel = RightGaugeSpeedChannel, RightGaugeTorqueChannel, RightGaugeSpeedChannel))
    End Sub

    Private Sub AddGaugeHeading(ByVal text As String)
        If ListGaugeMenu.Children.Count > 0 Then AddGaugeLine()
        Dim lbl As New TextBlock() With {
            .Text = text,
            .FontFamily = CType(FindResource("FontButtonLabels"), FontFamily),
            .FontSize = 11,
            .FontWeight = FontWeights.Bold,
            .FontStyle = FontStyles.Normal,
            .Margin = New Thickness(8, 4, 0, 4)
        }
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "ThemeModalHeaderFg")
        ListGaugeMenu.Children.Add(lbl)
    End Sub

    Private Sub AddGaugeLine()
        Dim line As New Border() With {.Height = 1, .Margin = New Thickness(4, 5, 4, 3)}
        line.SetResourceReference(Border.BackgroundProperty, "ThemeModalCardBorder")
        ListGaugeMenu.Children.Add(line)
    End Sub

    Private Sub AddGaugeRow(ByVal label As String, ByVal isActive As Boolean, ByVal onPick As Action,
                            Optional ByVal styleKey As String = Nothing)
        ' Viewbox: nama saluran yang panjang dikecilkan, bukan dipotong
        Dim btn As New Button() With {
            .Content = New Viewbox() With {
                .StretchDirection = StretchDirection.DownOnly,
                .Child = New TextBlock() With {.Text = label}},
            .Style = CType(FindResource(If(styleKey, If(isActive, "GaugeRowActiveButton", "GaugeRowButton"))), Style)
        }
        AddHandler btn.Click, Sub()
                                  CloseGaugeMenu()
                                  onPick()
                              End Sub
        ListGaugeMenu.Children.Add(btn)
    End Sub

    Private Sub ShowGaugeMenu(ByVal isLeftDial As Boolean, ByVal clickPos As Point)
        ListGaugeMenu.Children.Clear()

        If Not isLeftDial Then
            AddGaugeHeading("QUICK MODE")
            AddGaugeRow("SPEED  (KM/H)", Dial2Channel = RightGaugeSpeedChannel,
                        Sub() SetRightGaugeChannel(RightGaugeSpeedChannel))
            AddGaugeRow("TOTAL TORQUE  (NM)", Dial2Channel = RightGaugeTorqueChannel,
                        Sub() SetRightGaugeChannel(RightGaugeTorqueChannel))
        End If

        AddGaugeHeading(If(isLeftDial, "SELECT LEFT GAUGE CHANNEL", "SELECT RIGHT GAUGE CHANNEL"))

        Dim activeCh As Integer = If(isLeftDial, Dial1Channel, Dial2Channel)
        Dim channelCount As Integer = 15
        If UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.Cals.ComboBox1.Items.Count > 0 Then
            channelCount = Math.Min(UniDyn.Instance.Cals.ComboBox1.Items.Count, 27)
        End If

        For i As Integer = 1 To channelCount
            Dim chIdx As Integer = i
            Dim chName As String = GetDefaultChannelName(chIdx)
            Dim chUnit As String = ""

            If UniDyn.Instance IsNot Nothing Then
                If Not String.IsNullOrWhiteSpace(UniDyn.Instance.alab(chIdx)) Then chName = UniDyn.Instance.alab(chIdx)
                chUnit = UniDyn.Instance.auni(chIdx)
            End If

            Dim title As String = String.Format("CH{0}: {1}{2}", chIdx, chName.Trim(),
                                                If(String.IsNullOrWhiteSpace(chUnit), "", " (" & chUnit.Trim() & ")"))

            AddGaugeRow(title, chIdx = activeCh,
                Sub()
                    If isLeftDial Then
                        Dial1Channel = chIdx
                        SaveDialChannel("Dial1Channel", chIdx)
                        If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.Gch(1) = Dial1Channel
                        BuildRpmDial()
                        UpdateTelemetry(0)
                    Else
                        SetRightGaugeChannel(chIdx)
                    End If
                End Sub)
        Next

        AddGaugeLine()
        AddGaugeRow("OPEN FULL CALIBRATIONS...", False, Sub() ShowCalibrationModal(), "GaugeRowActionButton")

        ' Muncul di tempat klik, tapi sentiasa kekal dalam bingkai dashboard
        Dim host As FrameworkElement = CType(GaugeMenuOverlay.Parent, FrameworkElement)
        GaugeMenuOverlay.Visibility = Visibility.Visible
        CardGaugeMenu.Margin = New Thickness(0) ' margin lama jangan masuk dalam ukuran
        CardGaugeMenu.Measure(New Size(CardGaugeMenu.Width, Double.PositiveInfinity))
        Dim left As Double = Math.Max(8, Math.Min(clickPos.X, host.ActualWidth - CardGaugeMenu.Width - 8))
        Dim top As Double = Math.Max(8, Math.Min(clickPos.Y, host.ActualHeight - CardGaugeMenu.DesiredSize.Height - 8))
        CardGaugeMenu.Margin = New Thickness(left, top, 0, 0)
        ScrollGaugeMenu.ScrollToTop()
    End Sub

    Private Sub CloseGaugeMenu()
        GaugeMenuOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub GaugeMenuClose_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseGaugeMenu()
        e.Handled = True
    End Sub

    Private Function GetDefaultChannelName(ByVal ch As Integer) As String
        Select Case ch
            Case 1 : Return "RPM1 - Dyno"
            Case 2 : Return "RPM2 - Engine"
            Case 3 : Return "Eng Calc RPM"
            Case 4 : Return "Raw Dyno Torque"
            Case 5 : Return "Total Dyno Torque"
            Case 6 : Return "Engine Torque"
            Case 7 : Return "Power (kW)"
            Case 8 : Return "Power (hp)"
            Case 9 : Return "Load (%)"
            Case 10 : Return "AFR 1"
            Case 11 : Return "AFR 2"
            Case 12 : Return "Analog 3"
            Case 13 : Return "Temp"
            Case 14 : Return "Distance"
            Case 15 : Return "Linear Speed"
            Case Else : Return "Channel " & ch.ToString()
        End Select
    End Function

    ''' <summary>
    ''' Butang RUN FILE / RUN PULL: Memilih fail run CSV dan memainkan simulasi tarikan Dyno secara langsung (Playback Replay)
    ''' </summary>
    Private Sub BtnRunFile_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If _isPlaying Then
            StopPlayback()
            Return
        End If

        Dim targetPath As String = TxtFilePath.Text
        Dim ofd As New Microsoft.Win32.OpenFileDialog()
        ofd.Filter = "Dyno Run CSV (*.csv)|*.csv|All Files (*.*)|*.*"
        ofd.Title = "Select Dyno Test Run File (CSV)"

        If IO.File.Exists(targetPath) Then
            ofd.InitialDirectory = IO.Path.GetDirectoryName(targetPath)
            ofd.FileName = IO.Path.GetFileName(targetPath)
        ElseIf IO.Directory.Exists("C:\Dynomas") Then
            ofd.InitialDirectory = "C:\Dynomas"
        End If

        If ofd.ShowDialog() = True Then
            TxtFilePath.Text = ofd.FileName
            StartPlayback(ofd.FileName)
        End If
    End Sub

    ''' <summary>
    ''' Starts playback of CSV run line by line at 20Hz (50ms interval)
    ''' </summary>
    Public Sub StartPlayback(ByVal filePath As String)
        Try
            If Not IO.File.Exists(filePath) Then
                MessageBox.Show("CSV file not found: " & filePath, "Error", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If

            Dim lines As String() = IO.File.ReadAllLines(filePath)
            _csvDataLines.Clear()

            Dim headerFound As Boolean = False
            For Each line As String In lines
                Dim trimmed As String = line.Trim()
                If String.IsNullOrWhiteSpace(trimmed) Then Continue For

                If Not headerFound Then
                    If trimmed.StartsWith("Time,", StringComparison.OrdinalIgnoreCase) Then
                        headerFound = True
                    End If
                Else
                    _csvDataLines.Add(trimmed)
                End If
            Next

            If _csvDataLines.Count = 0 Then
                MessageBox.Show("No data rows found in this CSV file.", "Information", MessageBoxButton.OK, MessageBoxImage.Information)
                Return
            End If

            ' Imbas bacaan tertinggi untuk skala paksi automatik
            Dim maxHpFound As Double = 0
            Dim maxTorqFound As Double = 0
            Dim maxRpmFound As Double = 0
            Dim ci As System.Globalization.CultureInfo = System.Globalization.CultureInfo.InvariantCulture
            For Each l As String In _csvDataLines
                Dim parts As String() = l.Split(","c)
                If parts.Length > 8 Then
                    Dim hVal As Double = 0
                    Dim tVal As Double = 0
                    Dim rVal As Double = 0
                    Double.TryParse(parts(8).Trim(), System.Globalization.NumberStyles.Any, ci, hVal)
                    Double.TryParse(parts(6).Trim(), System.Globalization.NumberStyles.Any, ci, tVal)
                    ' same RPM column choice as PlaybackTimer_Tick: Engine RPM, then Clamp, then Dyno
                    Double.TryParse(parts(3).Trim(), System.Globalization.NumberStyles.Any, ci, rVal)
                    If rVal <= 0 Then Double.TryParse(parts(2).Trim(), System.Globalization.NumberStyles.Any, ci, rVal)
                    If rVal <= 0 Then Double.TryParse(parts(1).Trim(), System.Globalization.NumberStyles.Any, ci, rVal)
                    If hVal > maxHpFound Then maxHpFound = hVal
                    If tVal > maxTorqFound Then maxTorqFound = tVal
                    If rVal > maxRpmFound AndAlso rVal <= 30000 Then maxRpmFound = rVal
                End If
            Next
            _chartMaxRpm = If(maxRpmFound >= 1000, Math.Ceiling(maxRpmFound * 1.05 / 1000.0) * 1000.0, 15000.0)

            If maxHpFound > 120 Then
                _chartMaxHp = 180.0
            ElseIf maxHpFound > 60 Then
                _chartMaxHp = 120.0
            Else
                _chartMaxHp = 60.0
            End If

            If maxTorqFound > 100 Then
                _chartMaxNm = 150.0
            ElseIf maxTorqFound > 50 Then
                _chartMaxNm = 100.0
            Else
                _chartMaxNm = 50.0
            End If

            FitScaleToBaseline()
            BuildChartScale()
            RedrawChartCurves()

            ' Kosongkan garisan graf terdahulu dan reset rekod bacaan tertinggi
            ClearChartCurves()
            TxtMaxHp.Text = "0.0"
            TxtMaxNm.Text = "0.0"

            _playbackIndex = 0
            _isPlaying = True
            BtnRunFile.Content = "⏹ STOP"

            If _playbackTimer Is Nothing Then
                _playbackTimer = New System.Windows.Threading.DispatcherTimer()
                _playbackTimer.Interval = TimeSpan.FromMilliseconds(50)
                AddHandler _playbackTimer.Tick, AddressOf PlaybackTimer_Tick
            End If

            _playbackTimer.Start()
        Catch ex As Exception
            MessageBox.Show("Error opening file: " & ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Public Sub StopPlayback()
        If _playbackTimer IsNot Nothing Then
            _playbackTimer.Stop()
        End If
        _isPlaying = False
        BtnRunFile.Content = "▶ RUN PULL"
    End Sub

    Private Sub PlaybackTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        If _playbackIndex >= _csvDataLines.Count Then
            StopPlayback()
            Return
        End If

        Dim line As String = _csvDataLines(_playbackIndex)
        _playbackIndex += 1

        Dim cols As String() = line.Split(","c)
        If cols.Length >= 7 Then
            Dim ci As System.Globalization.CultureInfo = System.Globalization.CultureInfo.InvariantCulture
            Dim rpm As Double = 0
            Dim torq As Double = 0
            Dim hp As Double = 0
            Dim load As Double = 0
            Dim speedKmh As Double = 0
            Dim tps As Double = 100
            Dim temp As Double = 40
            Dim afr1 As Double = 12.8
            Dim afr2 As Double = 12.8

            ' Pemetaan Lajur CSV DYNOMAS:
            ' cols(0): Time
            ' cols(1): Dyno RPM
            ' cols(2): Clamp RPM
            ' cols(3): Engine RPM
            ' cols(6): Engine Torque (ENG TORK)
            ' cols(8): Horsepower (HP)
            ' cols(9): Load
            ' cols(10): AFR 1
            ' cols(11): AFR 2
            ' cols(12): TPS
            ' cols(13): Temp
            ' cols(15): Speed (KM/H)

            If cols.Length > 3 Then Double.TryParse(cols(3).Trim(), System.Globalization.NumberStyles.Any, ci, rpm)
            If rpm <= 0 AndAlso cols.Length > 2 Then Double.TryParse(cols(2).Trim(), System.Globalization.NumberStyles.Any, ci, rpm)
            If rpm <= 0 AndAlso cols.Length > 1 Then Double.TryParse(cols(1).Trim(), System.Globalization.NumberStyles.Any, ci, rpm)

            If cols.Length > 6 Then Double.TryParse(cols(6).Trim(), System.Globalization.NumberStyles.Any, ci, torq)
            If cols.Length > 8 Then Double.TryParse(cols(8).Trim(), System.Globalization.NumberStyles.Any, ci, hp)
            If cols.Length > 9 Then Double.TryParse(cols(9).Trim(), System.Globalization.NumberStyles.Any, ci, load)
            If cols.Length > 10 Then Double.TryParse(cols(10).Trim(), System.Globalization.NumberStyles.Any, ci, afr1)
            If cols.Length > 11 Then Double.TryParse(cols(11).Trim(), System.Globalization.NumberStyles.Any, ci, afr2)
            If cols.Length > 12 Then Double.TryParse(cols(12).Trim(), System.Globalization.NumberStyles.Any, ci, tps)
            If cols.Length > 13 Then Double.TryParse(cols(13).Trim(), System.Globalization.NumberStyles.Any, ci, temp)
            If cols.Length > 15 Then Double.TryParse(cols(15).Trim(), System.Globalization.NumberStyles.Any, ci, speedKmh)

            UpdateFromRealDyno(rpm, speedKmh, hp, torq, load, tps, temp, afr1, afr2)

            ' Lukis titik pada kotak graf (hanya bacaan pull yang sah; skala membesar sendiri jika perlu)
            If rpm <= 30000 Then AddChartSample(rpm, hp, torq)
        End If
    End Sub

    Private Sub BtnGraf_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ShowGraphWindow()
    End Sub

    Public Sub ShowGraphWindow()
        If DynoGraphWindow.Instance Is Nothing Then
            Dim w As New DynoGraphWindow()
            w.Show()
        Else
            DynoGraphWindow.Instance.UpdateHeader()
            DynoGraphWindow.Instance.LoadCurrentPullData()
            DynoGraphWindow.Instance.PlotAll()
            DynoGraphWindow.Instance.Show()
            DynoGraphWindow.Instance.Activate()
        End If
    End Sub

End Class
