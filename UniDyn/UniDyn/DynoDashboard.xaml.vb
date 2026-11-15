Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Shapes
Imports System.Windows.Input

''' <summary>
''' DynoDashboard.xaml.vb
''' Dashboard Utama Dyno KZR DYNOMAS (WPF Cyberpunk Edition)
''' Dilengkapi ATPS Speed Controller (0-5V), Tolok Jarum Analog, Carta Kuasa Realtime, dan Replay Playback
''' </summary>
Partial Public Class DynoDashboard
    Inherits Window

    Private _targetRpm As Integer = 7000
    Private _playbackTimer As System.Windows.Threading.DispatcherTimer = Nothing
    Private _csvDataLines As New List(Of String)()
    Private _playbackIndex As Integer = 0
    Private _isPlaying As Boolean = False
    Private _chartMaxHp As Double = 60.0
    Private _chartMaxNm As Double = 50.0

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

    Private Sub DynoDashboard_Loaded(ByVal sender As Object, ByVal e As RoutedEventArgs)
        InitThemeBrushes()
        AddHandler ThemeManager.ThemeChanged, AddressOf OnThemeChanged

        If UniDyn.Instance IsNot Nothing Then
            If UniDyn.Instance.Gch(1) > 0 Then Dial1Channel = UniDyn.Instance.Gch(1)
            If UniDyn.Instance.Gch(2) > 0 Then Dial2Channel = UniDyn.Instance.Gch(2)
        End If

        ApplyTheme(ThemeManager.IsLightMode)
        BuildRpmDial()
        BuildSpeedDial()
        BuildChartScale()

        AddHandler ChartGrid.SizeChanged, AddressOf ChartGrid_SizeChanged

        If UniDyn.Instance IsNot Nothing Then
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.LTagline.Text) Then
                TxtBannerTitle.Text = UniDyn.Instance.LTagline.Text
            ElseIf Not String.IsNullOrWhiteSpace(UniDyn.Instance.Cals.Tbtit.Text) Then
                TxtBannerTitle.Text = UniDyn.Instance.Cals.Tbtit.Text
            End If
        End If

        UpdateOnlineStatus()
        UpdateTelemetry(0)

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
            BtnTheme.Content = If(isLight, ChrW(&H263E) & " DARK", ChrW(&H2600) & " LIGHT")
            BtnTheme.ToolTip = If(isLight, "Switch to Dark Motorsport Theme", "Switch to Classic DynoMAS Teal Light Theme")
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

            If DialLeftBezel IsNot Nothing Then
                DialLeftBezel.Stroke = New SolidColorBrush(Color.FromRgb(0, 140, 140))
                DialLeftBezel.Fill = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            End If
            If DialRightBezel IsNot Nothing Then
                DialRightBezel.Stroke = New SolidColorBrush(Color.FromRgb(0, 140, 140))
                DialRightBezel.Fill = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            End If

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
            End If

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
                CardGearRatio.Background = New SolidColorBrush(Color.FromRgb(6, 18, 26))
                CardGearRatio.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If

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

    Private Sub ChartGrid_SizeChanged(ByVal sender As Object, ByVal e As SizeChangedEventArgs)
        BuildChartScale()
    End Sub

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
        Dim minorTicks As Integer = 2
        Dim redline As Double = If(isLeftDial, 10000.0, 120.0)
        Dim chName As String = If(isLeftDial, "ENGINE", "SPEED")
        Dim chUnit As String = If(isLeftDial, "RPM", "KM/H")
        Dim chDec As String = "N0"

        If UniDyn.Instance IsNot Nothing AndAlso ch >= 1 AndAlso ch <= 50 Then
            If UniDyn.Instance.amin(ch) <> 0 OrElse UniDyn.Instance.amax(ch) <> 0 Then
                minVal = UniDyn.Instance.amin(ch)
                maxVal = UniDyn.Instance.amax(ch)
            End If
            If UniDyn.Instance.amajtix(ch) > 0 Then majorTicks = UniDyn.Instance.amajtix(ch)
            If UniDyn.Instance.amintix(ch) > 0 Then minorTicks = UniDyn.Instance.amintix(ch)
            redline = UniDyn.Instance.a1(ch)
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.alab(ch)) Then chName = UniDyn.Instance.alab(ch)
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.auni(ch)) Then chUnit = UniDyn.Instance.auni(ch)
            If Not String.IsNullOrWhiteSpace(UniDyn.Instance.adec(ch)) Then chDec = UniDyn.Instance.adec(ch)
        End If

        If maxVal <= minVal Then maxVal = minVal + 100.0
        If majorTicks <= 0 Then majorTicks = 10
        If minorTicks < 1 Then minorTicks = 1

        Dim cx As Double = 200.0
        Dim cy As Double = 200.0
        Dim rTicks As Double = 180.0
        Dim rNums As Double = 148.0
        Dim startAngle As Double = 135.0
        Dim sweepAngle As Double = 270.0
        Dim range As Double = maxVal - minVal
        Dim stepVal As Double = range / CDbl(majorTicks)

        Dim isRpmK As Boolean = (chUnit.ToUpper().Contains("RPM") AndAlso maxVal >= 1000.0 AndAlso stepVal >= 1000.0 AndAlso (Math.Abs(stepVal Mod 1000.0) < 0.01))

        For i As Integer = 0 To majorTicks
            Dim frac As Double = i / CDbl(majorTicks)
            Dim deg As Double = startAngle + (frac * sweepAngle)
            Dim rad As Double = (deg * Math.PI) / 180.0
            Dim val As Double = minVal + (i * stepVal)

            Dim isRedline As Boolean = (redline > minVal AndAlso val >= redline)
            Dim isLight As Boolean = ThemeManager.IsLightMode
            Dim tickBrush As Brush = If(isRedline, New SolidColorBrush(Color.FromRgb(204, 0, 0)), If(isLight, New SolidColorBrush(Color.FromRgb(20, 25, 30)), New SolidColorBrush(Color.FromRgb(255, 255, 255))))
            Dim numBrush As Brush = If(isRedline, New SolidColorBrush(Color.FromRgb(204, 0, 0)), If(isLight, New SolidColorBrush(Color.FromRgb(15, 23, 42)), New SolidColorBrush(Color.FromRgb(255, 255, 255))))

            Dim tickLen As Double = 14.0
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
                numStr = (val / 1000.0).ToString("0")
            ElseIf stepVal >= 1.0 Then
                numStr = Math.Round(val).ToString()
            ElseIf stepVal >= 0.1 Then
                numStr = val.ToString("0.0")
            Else
                numStr = val.ToString("0.00")
            End If

            Dim fSize As Double = If(numStr.Length <= 2, 14.5, If(numStr.Length = 3, 13.0, 11.0))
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

                    Dim isSubRed As Boolean = (redline > minVal AndAlso subVal >= redline)
                    Dim subBrush As Brush = If(isSubRed, New SolidColorBrush(Color.FromRgb(204, 0, 0)), If(isLight, New SolidColorBrush(Color.FromRgb(0, 140, 140)), New SolidColorBrush(Color.FromArgb(180, 0, 240, 255))))

                    Dim isMid As Boolean = (minorTicks Mod 2 = 0 AndAlso subTick = (minorTicks \ 2))
                    Dim subLen As Double = If(isMid, 8.5, 5.0)
                    Dim subThick As Double = If(isMid, 1.8, 1.2)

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

        ' 2. Garisan grid menegak & Skala RPM (0k hingga 15k RPM)
        Dim rpmSteps As Integer() = {0, 2000, 4000, 6000, 8000, 10000, 12000, 14000, 15000}
        For Each r As Integer In rpmSteps
            Dim frac As Double = r / 15000.0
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

            Dim label As String = If(r = 0, "0", (r \ 1000).ToString() & "k")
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
        Dim temp As Double = If(rpm > 0, Math.Round(38.0 + ((rpm / 15000.0) * 15.0)), 25.0)

        UpdateFromRealDyno(rpm, speedKmh, hp, torq, loadPct, tps, temp)
    End Sub

    ' ================= ATPS / SPEED CONTROLLER EVENT HANDLERS =================
    Private Sub SliderAtps_ValueChanged(ByVal sender As Object, ByVal e As RoutedPropertyChangedEventArgs(Of Double))
        Dim pct As Double = e.NewValue
        Dim volt As Double = (pct / 100.0) * 5.0
        If TxtAtpsVal IsNot Nothing Then
            TxtAtpsVal.Text = String.Format("{0:0.0}% ({1:0.00}V)", pct, volt)
        End If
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
                UniDyn.Instance.ReconnectComPort()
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
            If ModalGearRatioOverlay.Visibility = Visibility.Visible Then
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

    Private Sub BtnSetting_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ShowCalibrationModal()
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

            ' Write Active Channel Inputs
            If CmbChannels.SelectedIndex >= 0 Then
                UniDyn.Instance.Cals.ComboBox1.SelectedIndex = CmbChannels.SelectedIndex
            End If
            SaveCurrentChannelInputs()

            ' Apply & Save calibrations in UniDyn
            UniDyn.Instance.ApplyCalsFromWpf()
            If UniDyn.Instance IsNot Nothing Then
                UniDyn.Instance.Gch(1) = Dial1Channel
                UniDyn.Instance.Gch(2) = Dial2Channel
            End If

            ' Rebuild Dashboard Dials with new scale / ticks / redlines
            RebuildAllDials()

            ' Update Dashboard shop banner
            TxtBannerTitle.Text = If(String.IsNullOrWhiteSpace(TxtCalTitle.Text), "YOUR NAME HERE", TxtCalTitle.Text)
        End If

        ModalCalOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub CmbChannels_SelectionChanged(ByVal sender As Object, ByVal e As SelectionChangedEventArgs)
        If _channelsInitialized AndAlso Not _isSwitchingChannel AndAlso UniDyn.Instance IsNot Nothing AndAlso CmbChannels.SelectedIndex >= 0 Then
            _isSwitchingChannel = True
            SaveCurrentChannelInputs()
            _currentChannelIndex = CmbChannels.SelectedIndex
            UniDyn.Instance.Cals.ComboBox1.SelectedIndex = CmbChannels.SelectedIndex
            LoadCurrentChannelInputs()
            _isSwitchingChannel = False
        End If
    End Sub

    Private Sub LoadCurrentChannelInputs()
        If UniDyn.Instance IsNot Nothing Then
            TxtChName.Text = UniDyn.Instance.Cals.tNAM.Text
            TxtChUnits.Text = UniDyn.Instance.Cals.tUNI.Text
            TxtChOffset.Text = UniDyn.Instance.Cals.tOF.Text
            TxtChFactor.Text = UniDyn.Instance.Cals.tFAC.Text
            TxtChMin.Text = UniDyn.Instance.Cals.tMIN.Text
            TxtChMax.Text = UniDyn.Instance.Cals.tMAX.Text
            TxtChA1.Text = UniDyn.Instance.Cals.TA1.Text
            TxtChA2.Text = UniDyn.Instance.Cals.TA2.Text
            TxtChFilter.Text = UniDyn.Instance.Cals.tFLT.Text
            TxtChMajorTicks.Text = UniDyn.Instance.Cals.tMAJ.Text
            TxtChMinorTicks.Text = UniDyn.Instance.Cals.tMNR.Text
            TxtChDecimals.Text = UniDyn.Instance.Cals.tDEC.Text
        End If
    End Sub

    Private Sub SaveCurrentChannelInputs()
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.Cals.tNAM.Text = TxtChName.Text
            UniDyn.Instance.Cals.tUNI.Text = TxtChUnits.Text
            UniDyn.Instance.Cals.tOF.Text = TxtChOffset.Text
            UniDyn.Instance.Cals.tFAC.Text = TxtChFactor.Text
            UniDyn.Instance.Cals.tMIN.Text = TxtChMin.Text
            UniDyn.Instance.Cals.tMAX.Text = TxtChMax.Text
            UniDyn.Instance.Cals.TA1.Text = TxtChA1.Text
            UniDyn.Instance.Cals.TA2.Text = TxtChA2.Text
            UniDyn.Instance.Cals.tFLT.Text = TxtChFilter.Text
            UniDyn.Instance.Cals.tMAJ.Text = TxtChMajorTicks.Text
            UniDyn.Instance.Cals.tMNR.Text = TxtChMinorTicks.Text
            UniDyn.Instance.Cals.tDEC.Text = TxtChDecimals.Text
        End If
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
            If UniDyn.Instance IsNot Nothing Then
                UniDyn.Instance.Close()
            End If
        Catch
        End Try
        Environment.Exit(0)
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

    Public Sub UpdateOnlineStatus()
        If BtnOnline Is Nothing Then Return
        Dim isOnline As Boolean = False
        If UniDyn.Instance IsNot Nothing Then
            isOnline = UniDyn.Instance.CheckComConnected()
        End If
        If isOnline Then
            BtnOnline.Content = "ONLINE (COM4)"
            BtnOnline.Background = New SolidColorBrush(Color.FromRgb(10, 40, 25))
            BtnOnline.Foreground = New SolidColorBrush(Color.FromRgb(0, 255, 136))
            BtnOnline.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 255, 136))
        Else
            BtnOnline.Content = "OFFLINE"
            BtnOnline.Background = New SolidColorBrush(Color.FromRgb(35, 10, 10))
            BtnOnline.Foreground = New SolidColorBrush(Color.FromRgb(255, 70, 70))
            BtnOnline.BorderBrush = New SolidColorBrush(Color.FromRgb(255, 70, 70))
        End If
    End Sub

    ' Target RPM Steppers
    Private Sub BtnRpmMinus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        _targetRpm = Math.Max(1000, _targetRpm - 100)
        TxtTargetRpm.Text = _targetRpm.ToString()
    End Sub

    Private Sub BtnRpmPlus_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        _targetRpm = Math.Min(15000, _targetRpm + 100)
        TxtTargetRpm.Text = _targetRpm.ToString()
    End Sub

    ' Quick TARE button
    Private Sub BtnTare_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        TxtTorq.Text = "0.0"
        TxtTopHp.Text = "0.0"
        TxtLoad.Text = "0"
        If PolylineHp IsNot Nothing Then PolylineHp.Points.Clear()
        If PolylineTorque IsNot Nothing Then PolylineTorque.Points.Clear()
        If UniDyn.Instance IsNot Nothing Then
            UniDyn.Instance.TriggerTare()
        End If
        BtnTare.Content = "TARED ✓"
        Dim t As New System.Threading.Timer(Sub()
                                                Dispatcher.Invoke(Sub() BtnTare.Content = "TARE ⚖")
                                            End Sub, Nothing, 1200, System.Threading.Timeout.Infinite)
    End Sub

    ' ================= MODERN GEAR RATIO MODAL =================
    Private _gearRatioTimer As System.Windows.Threading.DispatcherTimer = Nothing

    Public ReadOnly Property IsGearRatioModalOpen As Boolean
        Get
            Return ModalGearRatioOverlay IsNot Nothing AndAlso ModalGearRatioOverlay.Visibility = Visibility.Visible
        End Get
    End Property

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

    ' Fan Toggle Button
    Private Sub BtnFan_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        If BtnFan.Content.ToString().Contains("ON") Then
            BtnFan.Content = "FAN 🌀"
            BtnFan.Background = New SolidColorBrush(Color.FromRgb(5, 8, 12))
        Else
            BtnFan.Content = "FAN ON 🌀"
            BtnFan.Background = New SolidColorBrush(Color.FromRgb(0, 255, 136))
            BtnFan.Foreground = New SolidColorBrush(Color.FromRgb(0, 0, 0))
        End If
    End Sub

    ''' <summary>
    ''' Menerima data sebenar dari kabel USB/Serial mesin Dyno (daripada Sub main di UniDyn.vb)
    ''' </summary>
    Public Sub UpdateFromRealDyno(ByVal rpm As Double, ByVal speedKmh As Double, ByVal hp As Double, ByVal torq As Double, ByVal loadPct As Double, Optional ByVal tps As Double = 0, Optional ByVal temp As Double = 0, Optional ByVal afr1 As Double = 0, Optional ByVal afr2 As Double = 0)
        ' 1. Needle Dial 1 (Left)
        Dim val1 As Double = GetLiveChannelValue(Dial1Channel, rpm, speedKmh, hp, torq, loadPct)
        Dim min1 As Double = GetChannelMin(Dial1Channel, 0.0)
        Dim max1 As Double = GetChannelMax(Dial1Channel, 15000.0)
        Dim range1 As Double = Math.Max(1.0, max1 - min1)
        Dim frac1 As Double = Math.Min(Math.Max((val1 - min1) / range1, 0.0), 1.0)
        Dim angle1 As Double = -135.0 + (frac1 * 270.0)
        RpmNeedleTransform.Angle = angle1
        TxtDigitalRpm.Text = FormatChannelValue(val1, Dial1Channel)
        TxtTopRpmDyno.Text = Math.Round(rpm).ToString()

        ' 2. Needle Dial 2 (Right)
        Dim val2 As Double = GetLiveChannelValue(Dial2Channel, rpm, speedKmh, hp, torq, loadPct)
        Dim min2 As Double = GetChannelMin(Dial2Channel, 0.0)
        Dim max2 As Double = GetChannelMax(Dial2Channel, 240.0)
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
        If tps > 0 Then TxtTps.Text = Math.Round(tps).ToString()
        If temp > 0 Then TxtTemp.Text = Math.Round(temp).ToString()

        ' Dynamic AFR Warning
        If afr1 > 0 AndAlso TxtAfr1 IsNot Nothing Then
            TxtAfr1.Text = Math.Round(afr1, 1).ToString("F1")
            If afr1 > 13.5 Then
                TxtAfr1.Foreground = New SolidColorBrush(Color.FromRgb(255, 40, 40))
            ElseIf afr1 >= 12.2 AndAlso afr1 <= 13.2 Then
                TxtAfr1.Foreground = New SolidColorBrush(Color.FromRgb(0, 255, 136))
            Else
                TxtAfr1.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If
        End If

        If afr2 > 0 AndAlso TxtAfr2 IsNot Nothing Then
            TxtAfr2.Text = Math.Round(afr2, 1).ToString("F1")
            If afr2 > 13.5 Then
                TxtAfr2.Foreground = New SolidColorBrush(Color.FromRgb(255, 40, 40))
            ElseIf afr2 >= 12.2 AndAlso afr2 <= 13.2 Then
                TxtAfr2.Foreground = New SolidColorBrush(Color.FromRgb(0, 255, 136))
            Else
                TxtAfr2.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            End If
        End If

        ' Update Gear Ratio modal telemetry if open
        If ModalGearRatioOverlay IsNot Nothing AndAlso ModalGearRatioOverlay.Visibility = Visibility.Visible Then
            UpdateGearRatioTelemetry()
        End If
    End Sub

    Private Function GetLiveChannelValue(ByVal ch As Integer, ByVal defRpm As Double, ByVal defSpeed As Double, ByVal defHp As Double, ByVal defTorq As Double, ByVal defLoad As Double) As Double
        If ch >= 1 AndAlso ch <= 50 Then
            Dim rawVal As Double = a(ch)
            If rawVal <> 0.0 Then Return rawVal
        End If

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
        If MenuDial1 IsNot Nothing Then
            PopulateDialMenu(MenuDial1, True)
            MenuDial1.IsOpen = True
        End If
    End Sub

    Private Sub Dial2_Click(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        If MenuDial2 IsNot Nothing Then
            PopulateDialMenu(MenuDial2, False)
            MenuDial2.IsOpen = True
        End If
    End Sub

    Private Sub PopulateDialMenu(ByVal menu As ContextMenu, ByVal isLeftDial As Boolean)
        menu.Items.Clear()

        Dim header As New MenuItem() With {
            .Header = If(isLeftDial, "--- SELECT LEFT GAUGE CHANNEL ---", "--- SELECT RIGHT GAUGE CHANNEL ---"),
            .IsEnabled = False,
            .FontWeight = FontWeights.Bold,
            .Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
        }
        menu.Items.Add(header)
        menu.Items.Add(New Separator() With {.Background = New SolidColorBrush(Color.FromRgb(36, 52, 61))})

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

            Dim displayTitle As String = String.Format("CH{0}: {1}{2}", chIdx, chName, If(String.IsNullOrWhiteSpace(chUnit), "", " (" & chUnit & ")"))
            Dim item As New MenuItem() With {
                .Header = If(chIdx = activeCh, "✓  " & displayTitle, "    " & displayTitle),
                .FontWeight = If(chIdx = activeCh, FontWeights.Bold, FontWeights.Normal),
                .Foreground = If(chIdx = activeCh, New SolidColorBrush(Color.FromRgb(0, 240, 255)), New SolidColorBrush(Colors.White)),
                .Background = New SolidColorBrush(Color.FromRgb(10, 21, 28))
            }

            AddHandler item.Click, Sub()
                If isLeftDial Then
                    Dial1Channel = chIdx
                    If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.Gch(1) = Dial1Channel
                    BuildRpmDial()
                Else
                    Dial2Channel = chIdx
                    If UniDyn.Instance IsNot Nothing Then UniDyn.Instance.Gch(2) = Dial2Channel
                    BuildSpeedDial()
                End If
                UpdateTelemetry(0)
            End Sub

            menu.Items.Add(item)
        Next

        menu.Items.Add(New Separator() With {.Background = New SolidColorBrush(Color.FromRgb(36, 52, 61))})
        Dim calItem As New MenuItem() With {
            .Header = "⚙  Open Full Calibrations...",
            .Foreground = New SolidColorBrush(Color.FromRgb(255, 230, 0))
        }
        AddHandler calItem.Click, Sub()
            ShowCalibrationModal()
        End Sub
        menu.Items.Add(calItem)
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
            Dim ci As System.Globalization.CultureInfo = System.Globalization.CultureInfo.InvariantCulture
            For Each l As String In _csvDataLines
                Dim parts As String() = l.Split(","c)
                If parts.Length > 8 Then
                    Dim hVal As Double = 0
                    Dim tVal As Double = 0
                    Double.TryParse(parts(8).Trim(), System.Globalization.NumberStyles.Any, ci, hVal)
                    Double.TryParse(parts(6).Trim(), System.Globalization.NumberStyles.Any, ci, tVal)
                    If hVal > maxHpFound Then maxHpFound = hVal
                    If tVal > maxTorqFound Then maxTorqFound = tVal
                End If
            Next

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

            BuildChartScale()

            ' Kosongkan garisan graf terdahulu dan reset rekod bacaan tertinggi
            PolylineHp.Points.Clear()
            PolylineTorque.Points.Clear()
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

            ' Lukis titik pada kotak graf
            Dim w As Double = If(ChartGrid.ActualWidth > 50, ChartGrid.ActualWidth, 620.0)
            Dim h As Double = If(ChartGrid.ActualHeight > 50, ChartGrid.ActualHeight, 220.0)

            Dim leftMargin As Double = 36.0
            Dim rightMargin As Double = 36.0
            Dim topMargin As Double = 24.0
            Dim bottomMargin As Double = 22.0

            Dim plotW As Double = w - leftMargin - rightMargin
            Dim plotH As Double = h - topMargin - bottomMargin

            ' Hanya lukis titik bacaan pull yang sah (RPM >= 500 dan HP > 0 atau Torque > 0)
            If rpm >= 500 AndAlso rpm <= 15500 AndAlso (hp > 0 OrElse torq > 0) Then
                Dim rpmNorm As Double = Math.Max(0.0, Math.Min(1.0, rpm / 15000.0))
                Dim xPos As Double = leftMargin + (rpmNorm * plotW)

                Dim hpNorm As Double = Math.Max(0.0, Math.Min(1.0, hp / _chartMaxHp))
                Dim yHpPos As Double = (h - bottomMargin) - (hpNorm * plotH)

                Dim torqNorm As Double = Math.Max(0.0, Math.Min(1.0, torq / _chartMaxNm))
                Dim yTorqPos As Double = (h - bottomMargin) - (torqNorm * plotH)

                PolylineHp.Points.Add(New Windows.Point(xPos, yHpPos))
                PolylineTorque.Points.Add(New Windows.Point(xPos, yTorqPos))
            End If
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
