Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Media.Effects
Imports System.Windows.Media.Imaging
Imports System.Windows.Shapes

Public Class DynoGraphWindow

    Public Shared Property Instance As DynoGraphWindow

    ' Legacy data arrays
    Private FileDat(5, 3000, 30) As Double
    Private Datmax(5, 30) As Double
    Private Datmin(5, 30) As Double
    Private indmax(5, 30) As Integer
    Private ind(5, 6) As Integer
    Private filab(5, 30) As String

    Private runActive(5) As Boolean
    Private runFiles(5) As String
    Private runNumbers(5) As String
    Private runTimes(5) As String

    Private _xmark As Double = 0.5 ' Normalized cursor position (0.0 to 1.0)
    Private _isDraggingCursor As Boolean = False

    ' Current plotted scale bounds
    Private _curXmin As Double = 0
    Private _curXmax As Double = 10000
    Private _curY1min As Double = 0
    Private _curY1max As Double = 100
    Private _curY2min As Double = 0
    Private _curY2max As Double = 100
    Private _curAmin As Double = 10
    Private _curAmax As Double = 18

    Private _plotMarginLeft As Double = 60
    Private _plotMarginRight As Double = 60
    Private _plotMarginTop As Double = 22
    Private _plotMarginBottom As Double = 24

    Private _monoFont As New FontFamily(New Uri("pack://application:,,,/"), "./Fonts/#Orbitron, Orbitron, Consolas, Segoe UI")

    Public Sub New()
        InitializeComponent()
        Instance = Me
        InitializeChannels()
        AddHandler Loaded, AddressOf DynoGraphWindow_Loaded
        AddHandler SizeChanged, AddressOf DynoGraphWindow_SizeChanged
        AddHandler KeyDown, AddressOf DynoGraphWindow_KeyDown
    End Sub

    Private Sub DynoGraphWindow_SizeChanged(ByVal sender As Object, ByVal e As SizeChangedEventArgs)
        If Me.IsLoaded Then
            PlotAll()
        End If
    End Sub

    Private Const DWMWA_USE_IMMERSIVE_DARK_MODE As Integer = 20
    Private Const DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 As Integer = 19

    <DllImport("dwmapi.dll")>
    Private Shared Function DwmSetWindowAttribute(ByVal hwnd As IntPtr, ByVal attr As Integer, ByRef attrValue As Integer, ByVal attrSize As Integer) As Integer
    End Function

    Private Sub ApplyDarkMode(ByVal hwnd As IntPtr, ByVal isDark As Boolean)
        Try
            Dim modeVal As Integer = If(isDark, 1, 0)
            If DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, modeVal, Marshal.SizeOf(modeVal)) <> 0 Then
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, modeVal, Marshal.SizeOf(modeVal))
            End If
        Catch
        End Try
    End Sub

    Public Sub BtnThemeGraph_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ThemeManager.ToggleTheme()
    End Sub

    Private Sub OnThemeChanged(ByVal isLight As Boolean)
        Dispatcher.Invoke(Sub() ApplyTheme(isLight))
    End Sub

    Private Sub DynoGraphWindow_Closed(ByVal sender As Object, ByVal e As EventArgs)
        RemoveHandler ThemeManager.ThemeChanged, AddressOf OnThemeChanged
    End Sub

    ''' <summary>
    ''' Mengaplikasikan Tema Antara Muka Graph (Dark Motorsport vs Classic DynoMAS Teal Light)
    ''' </summary>
    Public Sub ApplyTheme(ByVal isLight As Boolean)
        Dim helper As New WindowInteropHelper(Me)
        If helper.Handle <> IntPtr.Zero Then
            ApplyDarkMode(helper.Handle, Not isLight)
        End If

        If BtnThemeGraph IsNot Nothing Then
            BtnThemeGraph.Content = If(isLight, "DARK", "LIGHT")
            BtnThemeGraph.ToolTip = If(isLight, "Switch to Dark Motorsport Theme", "Switch to Classic DYNOMAS Teal Light Theme")
        End If

        If isLight Then
            ' ===== CLASSIC DYNOMAS TEAL LIGHT MODE (OPTION B) =====
            If GraphOuterBorder IsNot Nothing Then
                GraphOuterBorder.Background = New SolidColorBrush(Color.FromRgb(0, 196, 196)) ' Classic Teal (#00C4C4)
                GraphOuterBorder.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 120, 120))
            End If

            If GraphTitleBar IsNot Nothing Then
                GraphTitleBar.Background = New SolidColorBrush(Color.FromRgb(240, 248, 250))
                GraphTitleBar.BorderBrush = New SolidColorBrush(Color.FromRgb(180, 215, 222))
            End If

            If GraphHeaderBar IsNot Nothing Then
                GraphHeaderBar.Background = Brushes.White
                GraphHeaderBar.BorderBrush = New SolidColorBrush(Color.FromRgb(180, 215, 222))
            End If

            If TxtShopName IsNot Nothing Then TxtShopName.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0)) ' Bold Red
            If TxtShopContact IsNot Nothing Then TxtShopContact.Foreground = New SolidColorBrush(Color.FromRgb(71, 85, 105)) ' Secondary text
            If TxtRunPath IsNot Nothing Then TxtRunPath.Foreground = New SolidColorBrush(Color.FromRgb(30, 41, 59))
            If ComStatusBorder IsNot Nothing Then
                ComStatusBorder.Background = New SolidColorBrush(Color.FromRgb(240, 250, 252))
                ComStatusBorder.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 140, 150))
            End If
            If TxtComStatus IsNot Nothing Then TxtComStatus.Foreground = New SolidColorBrush(Color.FromRgb(0, 100, 110))
            If TxtTimestamp IsNot Nothing Then TxtTimestamp.Foreground = New SolidColorBrush(Color.FromRgb(70, 90, 100))

            ' Charts: Pure White Plot Area!
            If BorderMainChart IsNot Nothing Then
                BorderMainChart.Background = Brushes.White
                BorderMainChart.BorderBrush = New SolidColorBrush(Color.FromRgb(180, 205, 215))
            End If
            If BorderAnalogChart IsNot Nothing Then
                BorderAnalogChart.Background = Brushes.White
                BorderAnalogChart.BorderBrush = New SolidColorBrush(Color.FromRgb(180, 205, 215))
            End If

            If TxtAxisY1Label IsNot Nothing Then TxtAxisY1Label.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If TxtAxisY2Label IsNot Nothing Then TxtAxisY2Label.Foreground = New SolidColorBrush(Color.FromRgb(0, 102, 204))
            If TxtAxisAnalogLabel IsNot Nothing Then TxtAxisAnalogLabel.Foreground = New SolidColorBrush(Color.FromRgb(0, 136, 50))

            ' Polylines (High-contrast for white background)
            If LineTorque1 IsNot Nothing Then LineTorque1.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If LinePower1 IsNot Nothing Then LinePower1.Stroke = New SolidColorBrush(Color.FromRgb(0, 102, 204))
            If LineTorque2 IsNot Nothing Then LineTorque2.Stroke = New SolidColorBrush(Color.FromRgb(220, 120, 0))
            If LinePower2 IsNot Nothing Then LinePower2.Stroke = New SolidColorBrush(Color.FromRgb(0, 140, 220))
            If LineAnalog1 IsNot Nothing Then LineAnalog1.Stroke = New SolidColorBrush(Color.FromRgb(0, 136, 50))

            If CursorLineMain IsNot Nothing Then CursorLineMain.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))
            If CursorLineAnalog IsNot Nothing Then CursorLineAnalog.Stroke = New SolidColorBrush(Color.FromRgb(204, 0, 0))

            ' Telemetry Matrix Card
            If BorderTelemetryMatrix IsNot Nothing Then
                BorderTelemetryMatrix.Background = Brushes.White
                BorderTelemetryMatrix.BorderBrush = New SolidColorBrush(Color.FromRgb(180, 205, 215))
            End If
            If BorderFooterDeck IsNot Nothing Then
                BorderFooterDeck.Background = New SolidColorBrush(Color.FromRgb(0, 196, 196))
                BorderFooterDeck.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 140, 140))
            End If

            ' Themed Button Brushes
            Resources("ThemeGraphBtnBg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeGraphBtnFg") = New SolidColorBrush(Color.FromRgb(0, 60, 68))
            Resources("ThemeGraphBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 136, 136))

            Resources("ThemeGraphActiveBtnBg") = New SolidColorBrush(Color.FromRgb(0, 136, 136))
            Resources("ThemeGraphActiveBtnFg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeGraphActiveBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 92, 92))

            ' Setup Modal (Light Mode)
            If SetupModal IsNot Nothing Then
                SetupModal.Background = New SolidColorBrush(Color.FromArgb(160, 0, 40, 40))
            End If
            If CardSetupMain IsNot Nothing Then
                CardSetupMain.Background = Brushes.White
                CardSetupMain.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 168, 168))
                CardSetupMain.Effect = New DropShadowEffect With {.Color = Colors.Black, .BlurRadius = 24, .Opacity = 0.25, .ShadowDepth = 4}
            End If
            If IconSetupHeader IsNot Nothing Then IconSetupHeader.Fill = New SolidColorBrush(Color.FromRgb(0, 106, 114))
            If TxtSetupHeader IsNot Nothing Then TxtSetupHeader.Foreground = New SolidColorBrush(Color.FromRgb(0, 106, 114))

            If CardSetupFilter IsNot Nothing Then
                CardSetupFilter.Background = New SolidColorBrush(Color.FromRgb(244, 249, 249))
                CardSetupFilter.BorderBrush = New SolidColorBrush(Color.FromRgb(182, 211, 214))
            End If
            If CardSetupChannels IsNot Nothing Then
                CardSetupChannels.Background = New SolidColorBrush(Color.FromRgb(244, 249, 249))
                CardSetupChannels.BorderBrush = New SolidColorBrush(Color.FromRgb(182, 211, 214))
            End If
            If CardSetupScale IsNot Nothing Then
                CardSetupScale.Background = New SolidColorBrush(Color.FromRgb(244, 249, 249))
                CardSetupScale.BorderBrush = New SolidColorBrush(Color.FromRgb(182, 211, 214))
            End If

            If TxtHdrFilter IsNot Nothing Then TxtHdrFilter.Foreground = New SolidColorBrush(Color.FromRgb(0, 106, 114))
            If TxtHdrFilterSub IsNot Nothing Then TxtHdrFilterSub.Foreground = New SolidColorBrush(Color.FromRgb(71, 85, 105))

            Dim darkSlate As New SolidColorBrush(Color.FromRgb(30, 41, 59))
            If TxtLblChanX IsNot Nothing Then TxtLblChanX.Foreground = darkSlate
            If TxtLblChanY1 IsNot Nothing Then TxtLblChanY1.Foreground = darkSlate
            If TxtLblChanY2 IsNot Nothing Then TxtLblChanY2.Foreground = darkSlate
            If TxtLblChanY3 IsNot Nothing Then TxtLblChanY3.Foreground = darkSlate
            If TxtLblChanY4 IsNot Nothing Then TxtLblChanY4.Foreground = darkSlate

            If TxtLblScaleX IsNot Nothing Then TxtLblScaleX.Foreground = darkSlate
            If TxtLblScaleAna IsNot Nothing Then TxtLblScaleAna.Foreground = darkSlate
            If TxtLblScaleY1 IsNot Nothing Then TxtLblScaleY1.Foreground = darkSlate
            If TxtLblScaleY2 IsNot Nothing Then TxtLblScaleY2.Foreground = darkSlate

            Dim lightInputBg As Brush = Brushes.White
            Dim lightInputBorder As New SolidColorBrush(Color.FromRgb(148, 163, 184))
            If TxtFilterAvg IsNot Nothing Then
                TxtFilterAvg.Background = lightInputBg
                TxtFilterAvg.Foreground = New SolidColorBrush(Color.FromRgb(0, 106, 114))
                TxtFilterAvg.BorderBrush = lightInputBorder
            End If
            If TxtScaleX IsNot Nothing Then
                TxtScaleX.Background = lightInputBg
                TxtScaleX.Foreground = New SolidColorBrush(Color.FromRgb(0, 106, 114))
                TxtScaleX.BorderBrush = lightInputBorder
            End If
            If TxtScaleAnaRef IsNot Nothing Then
                TxtScaleAnaRef.Background = lightInputBg
                TxtScaleAnaRef.Foreground = New SolidColorBrush(Color.FromRgb(180, 100, 0))
                TxtScaleAnaRef.BorderBrush = lightInputBorder
            End If
            If TxtScaleY1 IsNot Nothing Then
                TxtScaleY1.Background = lightInputBg
                TxtScaleY1.Foreground = New SolidColorBrush(Color.FromRgb(204, 0, 0))
                TxtScaleY1.BorderBrush = lightInputBorder
            End If
            If TxtScaleY2 IsNot Nothing Then
                TxtScaleY2.Background = lightInputBg
                TxtScaleY2.Foreground = New SolidColorBrush(Color.FromRgb(0, 102, 204))
                TxtScaleY2.BorderBrush = lightInputBorder
            End If
        Else
            ' ===== MODERN DARK MOTORSPORT THEME =====
            If GraphOuterBorder IsNot Nothing Then
                GraphOuterBorder.Background = New SolidColorBrush(Color.FromRgb(4, 9, 13))
                GraphOuterBorder.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 229, 255))
            End If

            If GraphTitleBar IsNot Nothing Then
                GraphTitleBar.Background = New SolidColorBrush(Color.FromRgb(7, 18, 26))
                GraphTitleBar.BorderBrush = New SolidColorBrush(Color.FromRgb(13, 37, 51))
            End If

            If GraphHeaderBar IsNot Nothing Then
                GraphHeaderBar.Background = New SolidColorBrush(Color.FromRgb(6, 16, 23))
                GraphHeaderBar.BorderBrush = New SolidColorBrush(Color.FromRgb(13, 37, 51))
            End If

            If TxtShopName IsNot Nothing Then TxtShopName.Foreground = New SolidColorBrush(Color.FromRgb(255, 51, 68))
            If TxtShopContact IsNot Nothing Then TxtShopContact.Foreground = New SolidColorBrush(Color.FromRgb(144, 164, 174))
            If TxtRunPath IsNot Nothing Then TxtRunPath.Foreground = New SolidColorBrush(Color.FromRgb(128, 216, 255))
            If ComStatusBorder IsNot Nothing Then
                ComStatusBorder.Background = New SolidColorBrush(Color.FromRgb(4, 18, 26))
                ComStatusBorder.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 142, 155))
            End If
            If TxtComStatus IsNot Nothing Then TxtComStatus.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If TxtTimestamp IsNot Nothing Then TxtTimestamp.Foreground = New SolidColorBrush(Color.FromRgb(144, 164, 174))

            If BorderMainChart IsNot Nothing Then
                BorderMainChart.Background = New SolidColorBrush(Color.FromRgb(3, 8, 12))
                BorderMainChart.BorderBrush = New SolidColorBrush(Color.FromRgb(14, 35, 48))
            End If
            If BorderAnalogChart IsNot Nothing Then
                BorderAnalogChart.Background = New SolidColorBrush(Color.FromRgb(3, 8, 12))
                BorderAnalogChart.BorderBrush = New SolidColorBrush(Color.FromRgb(14, 35, 48))
            End If

            If TxtAxisY1Label IsNot Nothing Then TxtAxisY1Label.Foreground = New SolidColorBrush(Color.FromRgb(255, 51, 85))
            If TxtAxisY2Label IsNot Nothing Then TxtAxisY2Label.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If TxtAxisAnalogLabel IsNot Nothing Then TxtAxisAnalogLabel.Foreground = New SolidColorBrush(Color.FromRgb(0, 255, 102))

            If LineTorque1 IsNot Nothing Then LineTorque1.Stroke = New SolidColorBrush(Color.FromRgb(255, 51, 85))
            If LinePower1 IsNot Nothing Then LinePower1.Stroke = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If LineTorque2 IsNot Nothing Then LineTorque2.Stroke = New SolidColorBrush(Color.FromRgb(255, 153, 0))
            If LinePower2 IsNot Nothing Then LinePower2.Stroke = New SolidColorBrush(Color.FromRgb(0, 136, 255))
            If LineAnalog1 IsNot Nothing Then LineAnalog1.Stroke = New SolidColorBrush(Color.FromRgb(0, 255, 102))

            If CursorLineMain IsNot Nothing Then CursorLineMain.Stroke = New SolidColorBrush(Color.FromRgb(255, 23, 68))
            If CursorLineAnalog IsNot Nothing Then CursorLineAnalog.Stroke = New SolidColorBrush(Color.FromRgb(255, 23, 68))

            If BorderTelemetryMatrix IsNot Nothing Then
                BorderTelemetryMatrix.Background = New SolidColorBrush(Color.FromRgb(6, 17, 24))
                BorderTelemetryMatrix.BorderBrush = New SolidColorBrush(Color.FromRgb(13, 37, 51))
            End If
            If BorderFooterDeck IsNot Nothing Then
                BorderFooterDeck.Background = New SolidColorBrush(Color.FromRgb(6, 17, 24))
                BorderFooterDeck.BorderBrush = New SolidColorBrush(Color.FromRgb(13, 37, 51))
            End If

            Resources("ThemeGraphBtnBg") = New SolidColorBrush(Color.FromRgb(8, 24, 34))
            Resources("ThemeGraphBtnFg") = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            Resources("ThemeGraphBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 162, 176))

            Resources("ThemeGraphActiveBtnBg") = New SolidColorBrush(Color.FromRgb(0, 102, 102))
            Resources("ThemeGraphActiveBtnFg") = New SolidColorBrush(Color.FromRgb(255, 255, 255))
            Resources("ThemeGraphActiveBtnBorder") = New SolidColorBrush(Color.FromRgb(0, 240, 255))

            ' Setup Modal (Dark Mode)
            If SetupModal IsNot Nothing Then
                SetupModal.Background = New SolidColorBrush(Color.FromArgb(221, 2, 6, 10))
            End If
            If CardSetupMain IsNot Nothing Then
                CardSetupMain.Background = New SolidColorBrush(Color.FromRgb(7, 19, 27))
                CardSetupMain.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 229, 255))
                CardSetupMain.Effect = Nothing
            End If
            If IconSetupHeader IsNot Nothing Then IconSetupHeader.Fill = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If TxtSetupHeader IsNot Nothing Then TxtSetupHeader.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))

            If CardSetupFilter IsNot Nothing Then
                CardSetupFilter.Background = New SolidColorBrush(Color.FromRgb(9, 26, 36))
                CardSetupFilter.BorderBrush = New SolidColorBrush(Color.FromRgb(14, 45, 62))
            End If
            If CardSetupChannels IsNot Nothing Then
                CardSetupChannels.Background = New SolidColorBrush(Color.FromRgb(9, 26, 36))
                CardSetupChannels.BorderBrush = New SolidColorBrush(Color.FromRgb(14, 45, 62))
            End If
            If CardSetupScale IsNot Nothing Then
                CardSetupScale.Background = New SolidColorBrush(Color.FromRgb(9, 26, 36))
                CardSetupScale.BorderBrush = New SolidColorBrush(Color.FromRgb(14, 45, 62))
            End If

            If TxtHdrFilter IsNot Nothing Then TxtHdrFilter.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            If TxtHdrFilterSub IsNot Nothing Then TxtHdrFilterSub.Foreground = New SolidColorBrush(Color.FromRgb(120, 144, 156))

            Dim cyanGray As New SolidColorBrush(Color.FromRgb(176, 190, 197))
            If TxtLblChanX IsNot Nothing Then TxtLblChanX.Foreground = cyanGray
            If TxtLblChanY1 IsNot Nothing Then TxtLblChanY1.Foreground = cyanGray
            If TxtLblChanY2 IsNot Nothing Then TxtLblChanY2.Foreground = cyanGray
            If TxtLblChanY3 IsNot Nothing Then TxtLblChanY3.Foreground = cyanGray
            If TxtLblChanY4 IsNot Nothing Then TxtLblChanY4.Foreground = cyanGray

            If TxtLblScaleX IsNot Nothing Then TxtLblScaleX.Foreground = cyanGray
            If TxtLblScaleAna IsNot Nothing Then TxtLblScaleAna.Foreground = cyanGray
            If TxtLblScaleY1 IsNot Nothing Then TxtLblScaleY1.Foreground = cyanGray
            If TxtLblScaleY2 IsNot Nothing Then TxtLblScaleY2.Foreground = cyanGray

            Dim darkInputBg As New SolidColorBrush(Color.FromRgb(3, 10, 15))
            Dim darkInputBorder As New SolidColorBrush(Color.FromRgb(0, 142, 155))
            If TxtFilterAvg IsNot Nothing Then
                TxtFilterAvg.Background = darkInputBg
                TxtFilterAvg.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                TxtFilterAvg.BorderBrush = darkInputBorder
            End If
            If TxtScaleX IsNot Nothing Then
                TxtScaleX.Background = darkInputBg
                TxtScaleX.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                TxtScaleX.BorderBrush = darkInputBorder
            End If
            If TxtScaleAnaRef IsNot Nothing Then
                TxtScaleAnaRef.Background = darkInputBg
                TxtScaleAnaRef.Foreground = New SolidColorBrush(Color.FromRgb(255, 170, 0))
                TxtScaleAnaRef.BorderBrush = New SolidColorBrush(Color.FromRgb(170, 102, 0))
            End If
            If TxtScaleY1 IsNot Nothing Then
                TxtScaleY1.Background = darkInputBg
                TxtScaleY1.Foreground = New SolidColorBrush(Color.FromRgb(255, 51, 68))
                TxtScaleY1.BorderBrush = New SolidColorBrush(Color.FromRgb(153, 17, 34))
            End If
            If TxtScaleY2 IsNot Nothing Then
                TxtScaleY2.Background = darkInputBg
                TxtScaleY2.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                TxtScaleY2.BorderBrush = darkInputBorder
            End If
        End If

        ApplyPolishTheme(isLight)

        If Me.IsLoaded Then
            PlotAll()
        End If
    End Sub

    Private Shared Function Rgb(ByVal r As Byte, ByVal g As Byte, ByVal b As Byte) As SolidColorBrush
        Return New SolidColorBrush(Color.FromRgb(r, g, b))
    End Function

    ' Theme colours for the polished chrome: title strip, run rows, run tags, watermark and red buttons.
    ' Run colours match each run's plot lines so the rows read as the chart legend.
    Private Sub ApplyPolishTheme(ByVal isLight As Boolean)
        Dim rowBorders(), runHeads(), runMax() As SolidColorBrush
        Dim rowBg, statsFg, mutedFg As SolidColorBrush

        If isLight Then
            rowBg = Rgb(244, 249, 249)
            statsFg = Rgb(30, 41, 59)
            mutedFg = Rgb(100, 116, 139)
            runHeads = {Rgb(0, 106, 114), Rgb(200, 100, 0), Rgb(0, 128, 60), Rgb(150, 120, 0)}
            rowBorders = {Rgb(0, 140, 150), Rgb(220, 160, 90), Rgb(120, 190, 140), Rgb(200, 180, 100)}
            runMax = {Rgb(71, 85, 105), Rgb(71, 85, 105), Rgb(71, 85, 105), Rgb(71, 85, 105)}

            If TxtGraphTitle IsNot Nothing Then TxtGraphTitle.Foreground = Rgb(0, 106, 114)
            If WatermarkInk IsNot Nothing Then WatermarkInk.Fill = Rgb(30, 41, 59)
            If TxtDuration IsNot Nothing Then TxtDuration.Foreground = statsFg
            If TxtTargetRef IsNot Nothing Then TxtTargetRef.Foreground = Rgb(180, 100, 0)

            If BadgeRun1 IsNot Nothing Then BadgeRun1.Background = Brushes.White : BadgeRun1.BorderBrush = Rgb(0, 136, 136)
            If BadgeRun2 IsNot Nothing Then BadgeRun2.Background = Brushes.White : BadgeRun2.BorderBrush = Rgb(200, 120, 40)
            If TxtRun1Badge IsNot Nothing Then TxtRun1Badge.Foreground = Rgb(0, 106, 114)
            If TxtRun2Badge IsNot Nothing Then TxtRun2Badge.Foreground = Rgb(180, 100, 0)

            Resources("ThemeGraphRedBtnBg") = Brushes.White
            Resources("ThemeGraphRedBtnFg") = Rgb(204, 0, 0)
            Resources("ThemeGraphRedBtnBorder") = Rgb(204, 0, 0)
        Else
            rowBg = Rgb(9, 26, 36)
            statsFg = Rgb(236, 239, 241)
            mutedFg = Rgb(84, 110, 122)
            runHeads = {Rgb(0, 240, 255), Rgb(255, 153, 0), Rgb(0, 230, 118), Rgb(255, 214, 0)}
            rowBorders = {Rgb(0, 142, 155), Rgb(178, 107, 0), Rgb(0, 128, 51), Rgb(136, 119, 0)}
            runMax = {Rgb(128, 216, 255), Rgb(255, 224, 130), Rgb(165, 214, 167), Rgb(255, 245, 157)}

            If TxtGraphTitle IsNot Nothing Then TxtGraphTitle.Foreground = Rgb(0, 240, 255)
            If WatermarkInk IsNot Nothing Then WatermarkInk.Fill = Brushes.White
            If TxtDuration IsNot Nothing Then TxtDuration.Foreground = statsFg
            If TxtTargetRef IsNot Nothing Then TxtTargetRef.Foreground = Rgb(255, 170, 0)

            If BadgeRun1 IsNot Nothing Then BadgeRun1.Background = Rgb(4, 18, 26) : BadgeRun1.BorderBrush = Rgb(0, 162, 176)
            If BadgeRun2 IsNot Nothing Then BadgeRun2.Background = Rgb(4, 18, 26) : BadgeRun2.BorderBrush = Rgb(170, 102, 0)
            If TxtRun1Badge IsNot Nothing Then TxtRun1Badge.Foreground = Rgb(0, 240, 255)
            If TxtRun2Badge IsNot Nothing Then TxtRun2Badge.Foreground = Rgb(255, 153, 0)

            Resources("ThemeGraphRedBtnBg") = Rgb(34, 7, 10)
            Resources("ThemeGraphRedBtnFg") = Rgb(255, 51, 68)
            Resources("ThemeGraphRedBtnBorder") = Rgb(204, 17, 34)
        End If

        If TxtGraphSubtitle IsNot Nothing Then TxtGraphSubtitle.Foreground = mutedFg
        If TxtGraphHint IsNot Nothing Then TxtGraphHint.Foreground = mutedFg
        If TxtCursorLabel IsNot Nothing Then TxtCursorLabel.Foreground = mutedFg

        Dim rows() As Border = {RowRun1, RowRun2, RowRun3, RowRun4}
        Dim heads() As TextBlock = {TxtHeaderRun1, TxtHeaderRun2, TxtHeaderRun3, TxtHeaderRun4}
        Dim stats() As TextBlock = {TxtStatsRun1, TxtStatsRun2, TxtStatsRun3, TxtStatsRun4}
        Dim maxs() As TextBlock = {TxtMaxRun1, TxtMaxRun2, TxtMaxRun3, TxtMaxRun4}
        For i = 0 To 3
            If rows(i) IsNot Nothing Then rows(i).Background = rowBg : rows(i).BorderBrush = rowBorders(i)
            If heads(i) IsNot Nothing Then heads(i).Foreground = runHeads(i)
            If stats(i) IsNot Nothing Then stats(i).Foreground = statsFg
            If maxs(i) IsNot Nothing Then maxs(i).Foreground = runMax(i)
        Next
    End Sub

    Private Sub DynoGraphWindow_Loaded(ByVal sender As Object, ByVal e As RoutedEventArgs)
        ' Apply Windows 10/11 Immersive Dark Mode to window handle
        Dim helper As New WindowInteropHelper(Me)
        If helper.Handle <> IntPtr.Zero Then
            ApplyDarkMode(helper.Handle, Not ThemeManager.IsLightMode)
        End If

        AddHandler ThemeManager.ThemeChanged, AddressOf OnThemeChanged
        AddHandler Closed, AddressOf DynoGraphWindow_Closed

        ApplyTheme(ThemeManager.IsLightMode)

        ' Ensure window fits perfectly within available laptop work area (prevents cutting off top/bottom)
        Dim waHeight As Double = SystemParameters.WorkArea.Height
        Dim waWidth As Double = SystemParameters.WorkArea.Width

        Me.MaxHeight = waHeight
        Me.MaxWidth = waWidth

        If Me.Height > waHeight - 20 Then
            Me.Height = waHeight - 20
        End If

        If Me.Width > waWidth - 30 Then
            Me.Width = waWidth - 30
        End If

        Me.Top = Math.Max(0.0, (waHeight - Me.Height) / 2)
        Me.Left = Math.Max(0.0, (waWidth - Me.Width) / 2)

        UpdateHeader()
        LoadCurrentPullData()
        PlotAll()
    End Sub

    Private Sub DynoGraphWindow_KeyDown(ByVal sender As Object, ByVal e As KeyEventArgs)
        If e.Key = Key.Escape Then
            If SetupModal.Visibility = Visibility.Visible Then
                SetupModal.Visibility = Visibility.Collapsed
            Else
                Me.Hide()
            End If
            e.Handled = True
        ElseIf e.Key = Key.Left OrElse e.Key = Key.OemComma Then
            _xmark = Math.Max(0.01, _xmark - 0.005)
            UpdateCursorAndStats()
            e.Handled = True
        ElseIf e.Key = Key.Right OrElse e.Key = Key.OemPeriod Then
            _xmark = Math.Min(0.99, _xmark + 0.005)
            UpdateCursorAndStats()
            e.Handled = True
        End If
    End Sub

    Public Sub NudgeCursor(ByVal delta As Double)
        _xmark = Math.Max(0.01, Math.Min(0.99, _xmark + delta))
        UpdateCursorAndStats()
    End Sub

    Public Sub LoadSamplePreviewData()
        runActive(1) = True
        runActive(2) = True
        runNumbers(1) = "23"
        runNumbers(2) = "22"
        runFiles(1) = "PULL_RUN23.CSV"
        runFiles(2) = "BASELINE_PULL.CSV"

        TxtShopName.Text = "DYNOMAS"
        TxtShopContact.Text = "TEL: 017 4094 599"
        TxtRunPath.Text = "C:\Dynomas\RUN"
        TxtTimestamp.Text = "15/11/2026 01:24:39"
        TxtDuration.Text = "12.4s"
        TxtRun1Badge.Text = "RUN 23"
        TxtRun2Badge.Text = "RUN 22"
        BtnLoadRun2.Content = "BASELINE_PULL.CSV"

        ' Populate Run 1 (Tuned: 35.8 HP @ 8800 RPM, 30.5 Nm @ 7200 RPM, AFR 12.8)
        Dim pt As Integer = 1
        For rpm As Integer = 3000 To 11000 Step 100
            Dim normRpm As Double = (rpm - 3000) / 8000.0
            Dim torq As Double = 18.0 + 31.0 * Math.Sin(normRpm * Math.PI)
            Dim hp As Double = (torq * rpm) / 9549.0 * 1.341
            Dim afr As Double = 13.5 - 0.9 * Math.Sin(normRpm * Math.PI)

            FileDat(1, pt, 4) = rpm
            FileDat(1, pt, 6) = torq
            FileDat(1, pt, 8) = hp
            FileDat(1, pt, 11) = afr
            pt += 1
        Next

        ' Populate Run 2 (Baseline: 30.2 HP @ 8400 RPM, 26.2 Nm @ 7000 RPM, AFR 13.4)
        Dim pt2 As Integer = 1
        For rpm As Integer = 3200 To 10600 Step 100
            Dim normRpm As Double = (rpm - 3200) / 7400.0
            Dim torq As Double = 16.0 + 26.5 * Math.Sin(normRpm * Math.PI)
            Dim hp As Double = (torq * rpm) / 9549.0 * 1.341
            Dim afr As Double = 14.1 - 0.7 * Math.Sin(normRpm * Math.PI)

            FileDat(2, pt2, 4) = rpm
            FileDat(2, pt2, 6) = torq
            FileDat(2, pt2, 8) = hp
            FileDat(2, pt2, 11) = afr
            pt2 += 1
        Next

        RecalculateExtremes(1)
        RecalculateExtremes(2)
        _xmark = 0.58
        PlotAll()
    End Sub

    Public Sub UpdateHeader()
        Try
            If UniDyn.Instance IsNot Nothing Then
                TxtShopName.Text = If(String.IsNullOrEmpty(UniDyn.Instance.ShopName), "DYNOMAS", UniDyn.Instance.ShopName)
                TxtShopContact.Text = If(String.IsNullOrEmpty(UniDyn.Instance.ShopCont), "TEL: 017 4094 599", UniDyn.Instance.ShopCont)
                TxtRunPath.Text = If(String.IsNullOrEmpty(UniDyn.Instance.runfile), "C:\Dynomas\RUN", UniDyn.Instance.runfile)
                TxtTimestamp.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")
                TxtDuration.Text = UniDyn.Instance.timelaps.ToString("F1") & "s"

                If UniDyn.Instance.COMport IsNot Nothing AndAlso UniDyn.Instance.COMport.IsOpen Then
                    TxtComStatus.Text = "CONTROLLER HARDWARE: ONLINE (" & UniDyn.Instance.COMport.PortName & ")"
                    TxtComStatus.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                    ComStatusBorder.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 162, 176))
                Else
                    TxtComStatus.Text = "CONTROLLER HARDWARE: READY (SIMULATION)"
                    TxtComStatus.Foreground = New SolidColorBrush(Color.FromRgb(0, 240, 255))
                    ComStatusBorder.BorderBrush = New SolidColorBrush(Color.FromRgb(0, 162, 176))
                End If
            End If
        Catch ex As Exception
        End Try
    End Sub

    Private Sub InitializeChannels()
        Dim defaultChannels As New List(Of String)()
        defaultChannels.Add("1: Time")
        defaultChannels.Add("2: Dyno RPM")
        defaultChannels.Add("3: Clamp RPM")
        defaultChannels.Add("4: Engine RPM")
        defaultChannels.Add("5: Dyno Torque")
        defaultChannels.Add("6: Engine Torque")
        defaultChannels.Add("7: Power (kW)")
        defaultChannels.Add("8: Power (HP)")
        defaultChannels.Add("9: Load (%)")
        defaultChannels.Add("10: Throttle (%)")
        defaultChannels.Add("11: AFR 1")
        defaultChannels.Add("12: AFR 2")
        defaultChannels.Add("13: Boost / MAP")
        defaultChannels.Add("14: Temp (°C)")
        defaultChannels.Add("15: Distance (m)")
        defaultChannels.Add("16: Speed (km/h)")

        CmbChannelX.ItemsSource = defaultChannels
        CmbChannelY1.ItemsSource = defaultChannels
        CmbChannelY2.ItemsSource = defaultChannels
        CmbChannelY3.ItemsSource = defaultChannels
        CmbChannelY4.ItemsSource = defaultChannels

        For ch = 1 To 4
            ind(ch, 1) = If(UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.xgraf > 0, UniDyn.Instance.xgraf, 4) ' Engine RPM
            ind(ch, 2) = If(UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.y1graf > 0, UniDyn.Instance.y1graf, 6) ' Torque
            ind(ch, 3) = If(UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.y2graf > 0, UniDyn.Instance.y2graf, 8) ' Power
            ind(ch, 4) = If(UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.y3graf > 0, UniDyn.Instance.y3graf, 11) ' AFR 1
            ind(ch, 5) = If(UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.y4graf > 0, UniDyn.Instance.y4graf, 12) ' AFR 2
        Next

        CmbChannelX.SelectedIndex = ind(1, 1) - 1
        CmbChannelY1.SelectedIndex = ind(1, 2) - 1
        CmbChannelY2.SelectedIndex = ind(1, 3) - 1
        CmbChannelY3.SelectedIndex = ind(1, 4) - 1
        CmbChannelY4.SelectedIndex = ind(1, 5) - 1

        TxtFilterAvg.Text = If(UniDyn.Instance IsNot Nothing, UniDyn.Instance.GraFilt.ToString(), "3")
        TxtScaleAnaRef.Text = "12.8"
    End Sub

    Public Sub LoadCurrentPullData()
        Try
            Dim maxPoints As Integer = If(UniDyn.Instance IsNot Nothing, UniDyn.Instance.points, 0)
            Dim dic As Integer = If(UniDyn.Instance IsNot Nothing, UniDyn.Instance.dic, 1)
            If dic < 1 Or dic > 4 Then dic = 1

            For i = 1 To 2000
                For j = 1 To 20
                    If UniDyn.Instance IsNot Nothing Then
                        FileDat(1, i, j) = UniDyn.Instance.pulldata(dic, i, j)
                    End If
                Next
            Next

            runActive(1) = (maxPoints > 5 OrElse FileDat(1, 10, ind(1, 1)) > 0)
            runNumbers(1) = If(UniDyn.Instance IsNot Nothing, UniDyn.Instance.run.ToString(), "1")
            runTimes(1) = If(UniDyn.Instance IsNot Nothing, UniDyn.Instance.timelaps.ToString("F1") & "s", "0.0s")
            TxtRun1Badge.Text = "RUN " & runNumbers(1)

            RecalculateExtremes(1)
        Catch ex As Exception
        End Try
    End Sub

    Public Sub LoadPullFile(ByVal ch As Integer, ByVal filePath As String)
        If ch < 1 OrElse ch > 4 Then Return
        If Not File.Exists(filePath) Then Return

        Try
            Dim lines As String() = File.ReadAllLines(filePath)
            If lines.Length < 5 Then Return

            Dim ci As CultureInfo = CultureInfo.InvariantCulture
            runFiles(ch) = filePath

            ' Line 2: Run number and timestamp
            Dim line2Cols As String() = lines(1).Split(","c)
            If line2Cols.Length > 1 Then
                Dim rNum As String = System.Text.RegularExpressions.Regex.Replace(line2Cols(1), "[^0-9]", "")
                runNumbers(ch) = If(String.IsNullOrEmpty(rNum), ch.ToString(), rNum)
            Else
                runNumbers(ch) = ch.ToString()
            End If

            If line2Cols.Length > 3 Then
                runTimes(ch) = line2Cols(3).Trim()
            End If

            ' Reset data slot
            For i = 1 To 2000
                For j = 1 To 27
                    FileDat(ch, i, j) = 0
                Next
            Next

            Dim ptIndex As Integer = 1
            For row = 4 To lines.Length - 1
                Dim line As String = lines(row).Trim()
                If String.IsNullOrEmpty(line) OrElse line.StartsWith("END", StringComparison.OrdinalIgnoreCase) Then
                    Exit For
                End If

                Dim cols As String() = line.Split(","c)
                For j = 1 To Math.Min(cols.Length, 27)
                    Dim val As Double = 0
                    Double.TryParse(cols(j - 1).Trim(), NumberStyles.Any, ci, val)
                    FileDat(ch, ptIndex, j) = val
                Next

                ptIndex += 1
                If ptIndex > 2000 Then Exit For
            Next

            runActive(ch) = (ptIndex > 5)

            If ch = 2 Then
                TxtRun2Badge.Text = "RUN " & runNumbers(2)
                BtnLoadRun2.Content = System.IO.Path.GetFileNameWithoutExtension(filePath)
            ElseIf ch = 3 Then
                BtnLoadRun3.Content = "RUN " & runNumbers(3)
            ElseIf ch = 4 Then
                BtnLoadRun4.Content = "RUN " & runNumbers(4)
            End If

            RecalculateExtremes(ch)
            PlotAll()
        Catch ex As Exception
            MessageBox.Show("Error loading pull file: " & ex.Message, "File Read Error", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Sub RecalculateExtremes(ByVal ch As Integer)
        For j = 1 To 27
            Datmax(ch, j) = 0
            Datmin(ch, j) = 1000000000.0
            indmax(ch, j) = 1
        Next

        For i = 1 To 2000
            If FileDat(ch, i, ind(ch, 1)) = 0 AndAlso i > 10 Then Exit For
            For j = 1 To 20
                Dim v As Double = FileDat(ch, i, j)
                If v > Datmax(ch, j) Then
                    Datmax(ch, j) = v
                    indmax(ch, j) = i
                End If
                If v < Datmin(ch, j) AndAlso v > 0 Then
                    Datmin(ch, j) = v
                End If
            Next
        Next
    End Sub

    Public Sub PlotAll()
        ' 1. Determine overall min/max bounds across all active runs
        Dim globalXmin As Double = 1000000000.0
        Dim globalXmax As Double = 0
        Dim globalY1max As Double = 0
        Dim globalY2max As Double = 0
        Dim hasAnyData As Boolean = False

        For ch = 1 To 4
            If runActive(ch) Then
                hasAnyData = True
                Dim xch As Integer = ind(ch, 1)
                Dim y1ch As Integer = ind(ch, 2)
                Dim y2ch As Integer = ind(ch, 3)

                If Datmin(ch, xch) < globalXmin Then globalXmin = Datmin(ch, xch)
                If Datmax(ch, xch) > globalXmax Then globalXmax = Datmax(ch, xch)
                If Datmax(ch, y1ch) > globalY1max Then globalY1max = Datmax(ch, y1ch)
                If Datmax(ch, y2ch) > globalY2max Then globalY2max = Datmax(ch, y2ch)
            End If
        Next

        If Not hasAnyData OrElse globalXmax <= 0 Then
            _curXmin = 0
            _curXmax = 12000
            _curY1min = 0
            _curY1max = 60
            _curY2min = 0
            _curY2max = 60
        Else
            _curXmin = Math.Floor(globalXmin / 500.0) * 500.0
            _curXmax = Math.Ceiling((globalXmax + 200.0) / 500.0) * 500.0
            If _curXmax <= _curXmin Then _curXmax = _curXmin + 1000

            _curY1min = 0
            _curY1max = Math.Ceiling((globalY1max * 1.15) / 10.0) * 10.0
            If _curY1max < 20 Then _curY1max = 50

            _curY2min = 0
            _curY2max = Math.Ceiling((globalY2max * 1.15) / 10.0) * 10.0
            If _curY2max < 20 Then _curY2max = 50
        End If

        _curAmin = 10.0
        _curAmax = 18.0

        DrawGridAndAxes()
        DrawDataPolylines()
        UpdateCursorAndStats()
    End Sub

    Private Sub GetDimensions(ByRef wMain As Double, ByRef hMain As Double, ByRef wAna As Double, ByRef hAna As Double)
        wMain = MainChartContainer.ActualWidth
        hMain = MainChartContainer.ActualHeight
        wAna = AnalogChartContainer.ActualWidth
        hAna = AnalogChartContainer.ActualHeight

        If wMain < 100 Then wMain = Math.Max(400.0, If(Me.ActualWidth > 100, Me.ActualWidth - 36, 1340.0 - 36))
        If hMain < 100 Then hMain = Math.Max(200.0, If(Me.ActualHeight > 100, (Me.ActualHeight - 200) * 0.72, 400.0))
        If wAna < 100 Then wAna = wMain
        If hAna < 100 Then hAna = Math.Max(80.0, If(Me.ActualHeight > 100, (Me.ActualHeight - 200) * 0.28, 150.0))
    End Sub

    Private Sub DrawGridAndAxes()
        CanvasMainGrid.Children.Clear()
        CanvasAnalogGrid.Children.Clear()

        Dim wMain, hMain, wAna, hAna As Double
        GetDimensions(wMain, hMain, wAna, hAna)

        Dim plotW As Double = wMain - _plotMarginLeft - _plotMarginRight
        Dim plotHMain As Double = hMain - _plotMarginTop - _plotMarginBottom
        Dim plotHAna As Double = hAna - _plotMarginTop - _plotMarginBottom

        Dim isLight As Boolean = ThemeManager.IsLightMode
        Dim gridMajorBrush As Brush
        Dim borderBrush As Brush
        Dim labelBrush As Brush
        Dim y1Brush As Brush
        Dim y2Brush As Brush
        Dim aBrush As Brush

        If isLight Then
            gridMajorBrush = New SolidColorBrush(Color.FromRgb(215, 228, 235)) ' Crisp light gray-cyan
            borderBrush = New SolidColorBrush(Color.FromRgb(160, 185, 195))
            labelBrush = New SolidColorBrush(Color.FromRgb(30, 45, 55)) ' Orbitron numbers in dark charcoal
            y1Brush = New SolidColorBrush(Color.FromRgb(204, 0, 0)) ' Torque Red
            y2Brush = New SolidColorBrush(Color.FromRgb(0, 102, 204)) ' Power Blue
            aBrush = New SolidColorBrush(Color.FromRgb(0, 136, 50)) ' Analog Green
        Else
            gridMajorBrush = New SolidColorBrush(Color.FromRgb(14, 38, 52))
            borderBrush = New SolidColorBrush(Color.FromRgb(20, 50, 70))
            labelBrush = New SolidColorBrush(Color.FromRgb(144, 164, 174))
            y1Brush = New SolidColorBrush(Color.FromRgb(255, 51, 85))
            y2Brush = New SolidColorBrush(Color.FromRgb(0, 240, 255))
            aBrush = New SolidColorBrush(Color.FromRgb(0, 255, 102))
        End If

        ' Outer boundary rectangle around plot area (Main Chart)
        Dim rectMain As New Rectangle() With {
            .Width = plotW, .Height = plotHMain,
            .Stroke = borderBrush, .StrokeThickness = 1,
            .SnapsToDevicePixels = True
        }
        CanvasMainGrid.Children.Add(rectMain)
        Canvas.SetLeft(rectMain, Math.Round(_plotMarginLeft))
        Canvas.SetTop(rectMain, Math.Round(_plotMarginTop))

        ' Outer boundary rectangle around plot area (Analog Chart)
        Dim rectAna As New Rectangle() With {
            .Width = plotW, .Height = plotHAna,
            .Stroke = borderBrush, .StrokeThickness = 1,
            .SnapsToDevicePixels = True
        }
        CanvasAnalogGrid.Children.Add(rectAna)
        Canvas.SetLeft(rectAna, Math.Round(_plotMarginLeft))
        Canvas.SetTop(rectAna, Math.Round(_plotMarginTop))

        ' Vertical Grid Lines & X-Axis Labels (10 divisions)
        Dim xDivs As Integer = 10
        For i = 0 To xDivs
            Dim norm As Double = i / CDbl(xDivs)
            Dim x As Double = Math.Round(_plotMarginLeft + norm * plotW)
            Dim val As Double = _curXmin + norm * (_curXmax - _curXmin)

            ' Main chart vertical line
            If i > 0 AndAlso i < xDivs Then
                Dim lineM As New Line() With {
                    .X1 = x, .Y1 = Math.Round(_plotMarginTop),
                    .X2 = x, .Y2 = Math.Round(_plotMarginTop + plotHMain),
                    .Stroke = gridMajorBrush, .StrokeThickness = 1,
                    .SnapsToDevicePixels = True
                }
                CanvasMainGrid.Children.Add(lineM)

                Dim lineA As New Line() With {
                    .X1 = x, .Y1 = Math.Round(_plotMarginTop),
                    .X2 = x, .Y2 = Math.Round(_plotMarginTop + plotHAna),
                    .Stroke = gridMajorBrush, .StrokeThickness = 1,
                    .SnapsToDevicePixels = True
                }
                CanvasAnalogGrid.Children.Add(lineA)
            End If

            ' Tick line at bottom of Main Chart
            Dim tickM As New Line() With {
                .X1 = x, .Y1 = Math.Round(_plotMarginTop + plotHMain),
                .X2 = x, .Y2 = Math.Round(_plotMarginTop + plotHMain + 4),
                .Stroke = labelBrush, .StrokeThickness = 1,
                .SnapsToDevicePixels = True
            }
            CanvasMainGrid.Children.Add(tickM)

            ' X Label below main chart
            Dim txtX As New TextBlock() With {
                .Text = val.ToString("N0"),
                .FontSize = 10,
                .FontWeight = FontWeights.Bold,
                .FontFamily = _monoFont,
                .Foreground = labelBrush
            }
            CanvasMainGrid.Children.Add(txtX)
            Canvas.SetLeft(txtX, x - 18)
            Canvas.SetTop(txtX, Math.Round(_plotMarginTop + plotHMain + 6))
        Next

        ' Horizontal Grid Lines & Y1/Y2 Labels for Main Chart (5 divisions)
        Dim yDivs As Integer = 5
        For i = 0 To yDivs
            Dim norm As Double = i / CDbl(yDivs)
            Dim y As Double = Math.Round((_plotMarginTop + plotHMain) - norm * plotHMain)
            Dim valY1 As Double = _curY1min + norm * (_curY1max - _curY1min)
            Dim valY2 As Double = _curY2min + norm * (_curY2max - _curY2min)

            If i > 0 AndAlso i < yDivs Then
                Dim lineH As New Line() With {
                    .X1 = Math.Round(_plotMarginLeft), .Y1 = y,
                    .X2 = Math.Round(_plotMarginLeft + plotW), .Y2 = y,
                    .Stroke = gridMajorBrush, .StrokeThickness = 1,
                    .SnapsToDevicePixels = True
                }
                CanvasMainGrid.Children.Add(lineH)
            End If

            ' Left Y1 Tick & Label (Torque)
            Dim tickY1 As New Line() With {
                .X1 = Math.Round(_plotMarginLeft - 4), .Y1 = y,
                .X2 = Math.Round(_plotMarginLeft), .Y2 = y,
                .Stroke = y1Brush, .StrokeThickness = 1,
                .SnapsToDevicePixels = True
            }
            CanvasMainGrid.Children.Add(tickY1)

            Dim txtY1 As New TextBlock() With {
                .Text = valY1.ToString("F0").PadLeft(4),
                .FontSize = 10.5,
                .FontWeight = FontWeights.Bold,
                .FontFamily = _monoFont,
                .Foreground = y1Brush
            }
            CanvasMainGrid.Children.Add(txtY1)
            Canvas.SetLeft(txtY1, 14)
            Canvas.SetTop(txtY1, y - 7)

            ' Right Y2 Tick & Label (Power)
            Dim tickY2 As New Line() With {
                .X1 = Math.Round(_plotMarginLeft + plotW), .Y1 = y,
                .X2 = Math.Round(_plotMarginLeft + plotW + 4), .Y2 = y,
                .Stroke = y2Brush, .StrokeThickness = 1,
                .SnapsToDevicePixels = True
            }
            CanvasMainGrid.Children.Add(tickY2)

            Dim txtY2 As New TextBlock() With {
                .Text = valY2.ToString("F0"),
                .FontSize = 10.5,
                .FontWeight = FontWeights.Bold,
                .FontFamily = _monoFont,
                .Foreground = y2Brush
            }
            CanvasMainGrid.Children.Add(txtY2)
            Canvas.SetLeft(txtY2, Math.Round(_plotMarginLeft + plotW + 8))
            Canvas.SetTop(txtY2, y - 7)
        Next

        ' Horizontal Grid Lines & Labels for Analog Chart (4 divisions, 10 to 18 AFR)
        Dim aDivs As Integer = 4
        For i = 0 To aDivs
            Dim norm As Double = i / CDbl(aDivs)
            Dim y As Double = Math.Round((_plotMarginTop + plotHAna) - norm * plotHAna)
            Dim valA As Double = _curAmin + norm * (_curAmax - _curAmin)

            If i > 0 AndAlso i < aDivs Then
                Dim lineH As New Line() With {
                    .X1 = Math.Round(_plotMarginLeft), .Y1 = y,
                    .X2 = Math.Round(_plotMarginLeft + plotW), .Y2 = y,
                    .Stroke = gridMajorBrush, .StrokeThickness = 1,
                    .SnapsToDevicePixels = True
                }
                CanvasAnalogGrid.Children.Add(lineH)
            End If

            Dim tickA As New Line() With {
                .X1 = Math.Round(_plotMarginLeft - 4), .Y1 = y,
                .X2 = Math.Round(_plotMarginLeft), .Y2 = y,
                .Stroke = aBrush, .StrokeThickness = 1,
                .SnapsToDevicePixels = True
            }
            CanvasAnalogGrid.Children.Add(tickA)

            Dim txtA As New TextBlock() With {
                .Text = valA.ToString("F1").PadLeft(5),
                .FontSize = 10,
                .FontWeight = FontWeights.Bold,
                .FontFamily = _monoFont,
                .Foreground = aBrush
            }
            CanvasAnalogGrid.Children.Add(txtA)
            Canvas.SetLeft(txtA, 14)
            Canvas.SetTop(txtA, y - 7)
        Next
    End Sub

    Private Sub DrawDataPolylines()
        Dim wMain, hMain, wAna, hAna As Double
        GetDimensions(wMain, hMain, wAna, hAna)

        Dim plotW As Double = wMain - _plotMarginLeft - _plotMarginRight
        Dim plotHMain As Double = hMain - _plotMarginTop - _plotMarginBottom
        Dim plotHAna As Double = hAna - _plotMarginTop - _plotMarginBottom

        ' Target Reference Line (e.g. 12.8 AFR)
        Dim targetAfr As Double = 12.8
        If UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.AnaRef >= 8.0 AndAlso UniDyn.Instance.AnaRef <= 25.0 Then
            targetAfr = UniDyn.Instance.AnaRef
        End If
        Dim normAfr As Double = Math.Max(0.0, Math.Min(1.0, (targetAfr - _curAmin) / (_curAmax - _curAmin)))
        Dim yAfrRef As Double = Math.Round((_plotMarginTop + plotHAna) - normAfr * plotHAna)

        LineAnalogRef.X1 = Math.Round(_plotMarginLeft)
        LineAnalogRef.X2 = Math.Round(_plotMarginLeft + plotW)
        LineAnalogRef.Y1 = yAfrRef
        LineAnalogRef.Y2 = yAfrRef

        ' Clear old points
        LineTorque1.Points.Clear() : LinePower1.Points.Clear() : LineAnalog1.Points.Clear()
        LineTorque2.Points.Clear() : LinePower2.Points.Clear() : LineAnalog2.Points.Clear()
        LineTorque3.Points.Clear() : LinePower3.Points.Clear() : LineAnalog3.Points.Clear()
        LineTorque4.Points.Clear() : LinePower4.Points.Clear() : LineAnalog4.Points.Clear()

        Dim filterVal As Integer = 3
        If UniDyn.Instance IsNot Nothing Then filterVal = UniDyn.Instance.GraFilt
        If filterVal < 0 Then filterVal = 0
        If filterVal > 10 Then filterVal = 10

        For ch = 1 To 4
            If Not runActive(ch) Then Continue For

            Dim lastdat As Integer = 2000
            For i = 1 To 2000
                If FileDat(ch, i, ind(ch, 1)) = 0 Then
                    lastdat = i - 1
                    Exit For
                End If
            Next
            If lastdat < 5 Then Continue For

            Dim targetTorqPoly As Polyline = If(ch = 1, LineTorque1, If(ch = 2, LineTorque2, If(ch = 3, LineTorque3, LineTorque4)))
            Dim targetPowPoly As Polyline = If(ch = 1, LinePower1, If(ch = 2, LinePower2, If(ch = 3, LinePower3, LinePower4)))
            Dim targetAnaPoly As Polyline = If(ch = 1, LineAnalog1, If(ch = 2, LineAnalog2, If(ch = 3, LineAnalog3, LineAnalog4)))

            ' Apply Averaged Trace Plotting
            For i = 1 To lastdat
                Dim i1 As Integer = Math.Max(1, i - filterVal)
                Dim i2 As Integer = Math.Min(lastdat, i + filterVal)
                Dim span As Integer = i2 - i1 + 1

                Dim sumX As Double = 0
                Dim sumY1 As Double = 0
                Dim sumY2 As Double = 0
                Dim sumY3 As Double = 0

                For j = i1 To i2
                    sumX += FileDat(ch, j, ind(ch, 1))
                    sumY1 += FileDat(ch, j, ind(ch, 2))
                    sumY2 += FileDat(ch, j, ind(ch, 3))
                    sumY3 += FileDat(ch, j, ind(ch, 4))
                Next

                Dim avgX As Double = sumX / span
                Dim avgY1 As Double = sumY1 / span
                Dim avgY2 As Double = sumY2 / span
                Dim avgY3 As Double = sumY3 / span

                If avgX < _curXmin OrElse avgX > _curXmax Then Continue For

                Dim normX As Double = (avgX - _curXmin) / (_curXmax - _curXmin)
                Dim pixelX As Double = _plotMarginLeft + normX * plotW

                ' Map Torque (Y1)
                Dim normY1 As Double = Math.Max(0.0, Math.Min(1.0, (avgY1 - _curY1min) / (_curY1max - _curY1min)))
                Dim pixelY1 As Double = (_plotMarginTop + plotHMain) - normY1 * plotHMain
                targetTorqPoly.Points.Add(New Point(pixelX, pixelY1))

                ' Map Power (Y2)
                Dim normY2 As Double = Math.Max(0.0, Math.Min(1.0, (avgY2 - _curY2min) / (_curY2max - _curY2min)))
                Dim pixelY2 As Double = (_plotMarginTop + plotHMain) - normY2 * plotHMain
                targetPowPoly.Points.Add(New Point(pixelX, pixelY2))

                ' Map Analog / AFR (Y3)
                If avgY3 >= 5.0 AndAlso avgY3 <= 25.0 Then
                    Dim normA As Double = Math.Max(0.0, Math.Min(1.0, (avgY3 - _curAmin) / (_curAmax - _curAmin)))
                    Dim pixelA As Double = (_plotMarginTop + plotHAna) - normA * plotHAna
                    targetAnaPoly.Points.Add(New Point(pixelX, pixelA))
                End If
            Next
        Next
    End Sub

    Private Sub UpdateCursorAndStats()
        Dim wMain, hMain, wAna, hAna As Double
        GetDimensions(wMain, hMain, wAna, hAna)

        Dim plotW As Double = wMain - _plotMarginLeft - _plotMarginRight
        Dim plotHMain As Double = hMain - _plotMarginTop - _plotMarginBottom
        Dim plotHAna As Double = hAna - _plotMarginTop - _plotMarginBottom

        ' Position cursor lines
        Dim cursorPixelX As Double = Math.Round(_plotMarginLeft + _xmark * plotW)

        CursorLineMain.X1 = cursorPixelX
        CursorLineMain.X2 = cursorPixelX
        CursorLineMain.Y1 = Math.Round(_plotMarginTop)
        CursorLineMain.Y2 = Math.Round(_plotMarginTop + plotHMain)

        CursorLineAnalog.X1 = cursorPixelX
        CursorLineAnalog.X2 = cursorPixelX
        CursorLineAnalog.Y1 = Math.Round(_plotMarginTop)
        CursorLineAnalog.Y2 = Math.Round(_plotMarginTop + plotHAna)

        Dim hasData As Boolean = (runActive(1) OrElse runActive(2) OrElse runActive(3) OrElse runActive(4))

        If hasData Then
            Dim curXVal As Double = _curXmin + _xmark * (_curXmax - _curXmin)
            TxtCursorX.Text = "RPM " & curXVal.ToString("N0")

            Dim targetAfr As Double = 12.8
            If UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.AnaRef >= 8.0 AndAlso UniDyn.Instance.AnaRef <= 25.0 Then
                targetAfr = UniDyn.Instance.AnaRef
            End If
            TxtTargetRef.Text = "TARGET AFR " & targetAfr.ToString("F1")

            UpdateRunStatsDisplay(1, curXVal, TxtHeaderRun1, TxtStatsRun1, TxtMaxRun1)
            UpdateRunStatsDisplay(2, curXVal, TxtHeaderRun2, TxtStatsRun2, TxtMaxRun2)
            UpdateRunStatsDisplay(3, curXVal, TxtHeaderRun3, TxtStatsRun3, TxtMaxRun3)
            UpdateRunStatsDisplay(4, curXVal, TxtHeaderRun4, TxtStatsRun4, TxtMaxRun4)
        Else
            TxtCursorX.Text = "NO PULL LOADED"
            TxtTargetRef.Text = "TARGET AFR 12.8"
            ResetRunStatsDisplay(1, TxtHeaderRun1, TxtStatsRun1, TxtMaxRun1)
            ResetRunStatsDisplay(2, TxtHeaderRun2, TxtStatsRun2, TxtMaxRun2)
            ResetRunStatsDisplay(3, TxtHeaderRun3, TxtStatsRun3, TxtMaxRun3)
            ResetRunStatsDisplay(4, TxtHeaderRun4, TxtStatsRun4, TxtMaxRun4)
        End If
    End Sub

    Private Shared ReadOnly DASH As String = ChrW(&H2013)

    Private Sub ResetRunStatsDisplay(ByVal ch As Integer, ByVal headerTxt As TextBlock, ByVal statsTxt As TextBlock, ByVal maxTxt As TextBlock)
        headerTxt.Text = "■ RUN " & ch & If(ch = 1, " (CURRENT)", "")
        statsTxt.Text = "HP " & DASH & "   TORK " & DASH & "   AFR " & DASH
        maxTxt.Text = "MAX " & DASH
    End Sub

    Private Sub UpdateRunStatsDisplay(ByVal ch As Integer, ByVal targetX As Double, ByVal headerTxt As TextBlock, ByVal statsTxt As TextBlock, ByVal maxTxt As TextBlock)
        If Not runActive(ch) Then
            ResetRunStatsDisplay(ch, headerTxt, statsTxt, maxTxt)
            Return
        End If

        headerTxt.Text = "■ RUN " & runNumbers(ch) & If(ch = 1, " (CURRENT)", "")

        Dim minDiff As Double = Double.MaxValue
        Dim bestIndex As Integer = 1

        For i = 1 To 2000
            If FileDat(ch, i, ind(ch, 1)) = 0 AndAlso i > 10 Then Exit For
            Dim diff As Double = Math.Abs(FileDat(ch, i, ind(ch, 1)) - targetX)
            If diff < minDiff Then
                minDiff = diff
                bestIndex = i
            End If
        Next

        Dim curTorq As Double = FileDat(ch, bestIndex, ind(ch, 2))
        Dim curHp As Double = FileDat(ch, bestIndex, ind(ch, 3))
        Dim curAfr As Double = FileDat(ch, bestIndex, ind(ch, 4))

        statsTxt.Text = String.Format("HP {0:F1}   TORK {1:F1} Nm   AFR {2:F1}", curHp, curTorq, curAfr)

        Dim maxHp As Double = Datmax(ch, ind(ch, 3))
        Dim maxHpRpm As Double = FileDat(ch, indmax(ch, ind(ch, 3)), ind(ch, 1))
        Dim maxTorq As Double = Datmax(ch, ind(ch, 2))
        Dim maxTorqRpm As Double = FileDat(ch, indmax(ch, ind(ch, 2)), ind(ch, 1))

        maxTxt.Text = String.Format("MAX {0:F1} HP @ {1:N0} RPM", maxHp, maxHpRpm)
    End Sub

    ' Mouse Interaction for interactive cursor
    Private Sub Chart_MouseLeftButtonDown(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        _isDraggingCursor = True
        Dim pt As Point = e.GetPosition(MainChartContainer)
        HandleCursorMove(pt.X)
    End Sub

    Private Sub Chart_MouseMove(ByVal sender As Object, ByVal e As MouseEventArgs)
        If _isDraggingCursor Then
            Dim pt As Point = e.GetPosition(MainChartContainer)
            HandleCursorMove(pt.X)
        End If
    End Sub

    Private Sub Chart_MouseLeftButtonUp(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        _isDraggingCursor = False
    End Sub

    Private Sub HandleCursorMove(ByVal mouseX As Double)
        Dim wMain, hMain, wAna, hAna As Double
        GetDimensions(wMain, hMain, wAna, hAna)
        Dim plotW As Double = wMain - _plotMarginLeft - _plotMarginRight

        _xmark = Math.Max(0.005, Math.Min(0.995, (mouseX - _plotMarginLeft) / plotW))
        UpdateCursorAndStats()
    End Sub

    ' Window Chrome buttons
    Private Sub TitleBar_MouseLeftButtonDown(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        If e.ButtonState = MouseButtonState.Pressed Then
            Me.DragMove()
        End If
    End Sub

    Private Sub BtnMinimize_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Me.WindowState = WindowState.Minimized
    End Sub

    Private Sub BtnMaximize_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Me.WindowState = If(Me.WindowState = WindowState.Maximized, WindowState.Normal, WindowState.Maximized)
    End Sub

    Private Sub BtnExit_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Me.Hide()
    End Sub

    ' Footer Deck Buttons
    Private Sub BtnCurrentPull_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        LoadCurrentPullData()
        PlotAll()
    End Sub

    Private Sub BtnLoadRun2_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim ofd As New Microsoft.Win32.OpenFileDialog()
        ofd.Filter = "CSV Dyno Pull Files (*.csv)|*.csv|All Files (*.*)|*.*"
        ofd.Title = "Open Run 2 Pull Data File"
        If ofd.ShowDialog() = True Then
            LoadPullFile(2, ofd.FileName)
        End If
    End Sub

    Private Sub BtnLoadRun3_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim ofd As New Microsoft.Win32.OpenFileDialog()
        ofd.Filter = "CSV Dyno Pull Files (*.csv)|*.csv|All Files (*.*)|*.*"
        ofd.Title = "Open Run 3 Pull Data File"
        If ofd.ShowDialog() = True Then
            LoadPullFile(3, ofd.FileName)
        End If
    End Sub

    Private Sub BtnLoadRun4_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim ofd As New Microsoft.Win32.OpenFileDialog()
        ofd.Filter = "CSV Dyno Pull Files (*.csv)|*.csv|All Files (*.*)|*.*"
        ofd.Title = "Open Run 4 Pull Data File"
        If ofd.ShowDialog() = True Then
            LoadPullFile(4, ofd.FileName)
        End If
    End Sub

    Private Sub BtnClearOverlays_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        For ch = 2 To 4
            runActive(ch) = False
            runFiles(ch) = ""
            runNumbers(ch) = "-"
            runTimes(ch) = ""
            For i = 1 To 2000
                For j = 1 To 27
                    FileDat(ch, i, j) = 0
                Next
            Next
        Next

        TxtRun2Badge.Text = "RUN " & DASH
        BtnLoadRun2.Content = "LOAD RUN FILE"
        BtnLoadRun3.Content = "GRAF 3"
        BtnLoadRun4.Content = "GRAF 4"

        PlotAll()
    End Sub

    ' Export JPG
    Private Sub BtnExportJpg_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim sfd As New Microsoft.Win32.SaveFileDialog()
            sfd.Filter = "JPEG Image (*.jpg)|*.jpg"
            sfd.FileName = "DynoPull_Run" & runNumbers(1) & "_" & DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".jpg"
            sfd.Title = "Save Graph Screenshot"

            If sfd.ShowDialog() = True Then
                Dim w As Integer = CInt(RootGrid.ActualWidth)
                Dim h As Integer = CInt(RootGrid.ActualHeight)

                Dim rtb As New RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32)
                rtb.Render(RootGrid)

                Dim encoder As New JpegBitmapEncoder()
                encoder.QualityLevel = 98
                encoder.Frames.Add(BitmapFrame.Create(rtb))

                Using fs As New FileStream(sfd.FileName, FileMode.Create)
                    encoder.Save(fs)
                End Using

                MessageBox.Show("Graph screenshot successfully saved to:" & vbCrLf & sfd.FileName, "Export Successful", MessageBoxButton.OK, MessageBoxImage.Information)
            End If
        Catch ex As Exception
            MessageBox.Show("Error saving JPG: " & ex.Message, "Export Error", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    ' Print Graph
    Private Sub BtnPrint_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim printDlg As New PrintDialog()
            If printDlg.ShowDialog() = True Then
                printDlg.PrintVisual(RootGrid, "DYNOMAS Power & Torque Graph Report")
            End If
        Catch ex As Exception
            MessageBox.Show("Printing Error: " & ex.Message, "Print Failed", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    ' Excel / CSV Report Export
    Private Sub BtnExportReport_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim sfd As New Microsoft.Win32.SaveFileDialog()
            sfd.Filter = "CSV Pull Report (*.csv)|*.csv"
            sfd.FileName = "DynoReport_Run" & runNumbers(1) & "_" & DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".csv"
            sfd.Title = "Export Test Summary Report"

            If sfd.ShowDialog() = True Then
                Using sw As New StreamWriter(sfd.FileName)
                    sw.WriteLine("DYNOMAS Dynamometer Pull Report")
                    sw.WriteLine(String.Format("Run Number: {0}, Date: {1}, Shop: {2}, Contact: {3}", runNumbers(1), DateTime.Now.ToString("g"), TxtShopName.Text, TxtShopContact.Text))
                    sw.WriteLine(String.Format("Peak Power: {0}, Peak Torque: {1}", TxtMaxRun1.Text, ""))
                    sw.WriteLine("Time (s),Dyno RPM,Clamp RPM,Engine RPM,Dyno Torque,Engine Torque,Power (kW),Power (HP),Load (%),Throttle (%),AFR 1,AFR 2,Boost / MAP,Temp (C),Distance (m),Speed (km/h)")

                    For i = 1 To 2000
                        If FileDat(1, i, ind(1, 1)) = 0 AndAlso i > 10 Then Exit For
                        Dim rowVals As New List(Of String)()
                        For j = 1 To 16
                            rowVals.Add(FileDat(1, i, j).ToString("F2", CultureInfo.InvariantCulture))
                        Next
                        sw.WriteLine(String.Join(",", rowVals))
                    Next
                End Using

                MessageBox.Show("Dyno pull report successfully exported to:" & vbCrLf & sfd.FileName, "Report Exported", MessageBoxButton.OK, MessageBoxImage.Information)
            End If
        Catch ex As Exception
            MessageBox.Show("Export Error: " & ex.Message, "Report Failed", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    ' Setup Modal
    Public Sub OpenSetupModal()
        SetupModal.Visibility = Visibility.Visible
    End Sub

    Public Sub CloseSetupModal()
        SetupModal.Visibility = Visibility.Collapsed
    End Sub

    Private Sub BtnSetup_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        SetupModal.Visibility = Visibility.Visible
    End Sub

    Private Sub BtnCloseSetup_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        SetupModal.Visibility = Visibility.Collapsed
    End Sub

    Private Sub SetupModal_BackdropClick(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        SetupModal.Visibility = Visibility.Collapsed
    End Sub

    Private Sub SetupModal_CardClick(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        e.Handled = True
    End Sub

    Private Sub BtnApplySetup_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim newFilter As Integer = 3
            If Integer.TryParse(TxtFilterAvg.Text.Trim(), newFilter) Then
                If UniDyn.Instance IsNot Nothing Then
                    UniDyn.Instance.GraFilt = Math.Max(0, Math.Min(10, newFilter))
                End If
            End If

            Dim newAnaRef As Double = 12.8
            If Double.TryParse(TxtScaleAnaRef.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, newAnaRef) Then
                If UniDyn.Instance IsNot Nothing Then
                    UniDyn.Instance.AnaRef = CSng(newAnaRef)
                End If
            End If

            For ch = 1 To 4
                ind(ch, 1) = CmbChannelX.SelectedIndex + 1
                ind(ch, 2) = CmbChannelY1.SelectedIndex + 1
                ind(ch, 3) = CmbChannelY2.SelectedIndex + 1
                ind(ch, 4) = CmbChannelY3.SelectedIndex + 1
                ind(ch, 5) = CmbChannelY4.SelectedIndex + 1
            Next

            If UniDyn.Instance IsNot Nothing Then
                UniDyn.Instance.xgraf = ind(1, 1)
                UniDyn.Instance.y1graf = ind(1, 2)
                UniDyn.Instance.y2graf = ind(1, 3)
                UniDyn.Instance.y3graf = ind(1, 4)
                UniDyn.Instance.y4graf = ind(1, 5)
            End If

            SetupModal.Visibility = Visibility.Collapsed
            PlotAll()
        Catch ex As Exception
            MessageBox.Show("Error applying settings: " & ex.Message, "Settings Error", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

End Class
