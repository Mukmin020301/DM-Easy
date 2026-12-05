Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Shapes

''' <summary>
''' Window graf ikut mockup KZR: Hp (garis penuh) dan Nm (garis putus) sampai 4 run,
''' jadual MAX + nilai pada cursor, dan graf AFR di bawah.
''' </summary>
Public Class DynoGraphWindow

    Public Shared Property Instance As DynoGraphWindow

    Private Const MaxRows As Integer = 2000
    Private Const MaxCols As Integer = 30

    ' Lajur data pull (sama dengan fail CSV)
    Private Const ColTime As Integer = 1
    Private Const ColEngineRpm As Integer = 4
    Private Const ColTorqueNm As Integer = 7
    Private Const ColPowerHp As Integer = 9
    Private Const ColAfr As Integer = 11
    Private Const ColVolt As Integer = 30

    Private FileDat(4, MaxRows, MaxCols) As Double

    Private runActive(4) As Boolean
    Private runFiles(4) As String
    Private runNumbers(4) As String
    Private runNames(4) As String
    Private runIsEcu(4) As Boolean          'True = ECU Kozi, False = OBD-II standard
    Private runCount(4) As Integer          'Bilangan titik data

    Private _chanX As Integer = ColEngineRpm
    Private _chanHp As Integer = ColPowerHp
    Private _chanNm As Integer = ColTorqueNm
    Private _chanAfr As Integer = ColAfr
    Private _forcedYmax As Double = 0       '0 = auto

    Private _xmark As Double = 0.5          'Kedudukan cursor (0..1)
    Private _cursorToPeak As Boolean = True 'Letak cursor pada Hp maksimum selepas data baru
    Private _isDraggingCursor As Boolean = False

    Private _curXmin As Double = 4000
    Private _curXmax As Double = 10500
    Private _curXstep As Double = 500
    Private _curYmax As Double = 20
    Private Const AfrMin As Double = 8.0
    Private Const AfrMax As Double = 16.0

    Private Const MarginLeft As Double = 62
    Private Const MarginRight As Double = 62
    Private Const MainTop As Double = 14
    Private Const MainBottom As Double = 24
    Private Const AfrTop As Double = 10
    Private Const AfrBottom As Double = 22

    Private Shared ReadOnly TableHeads As String() = {"RPM", "HP", "TORQUE", "AFR", "TPS", "TEMP", "IAT", "MAP", "VOLT", "TIME"}
    Private Shared ReadOnly TableWidths As Double() = {1.45, 1.0, 1.4, 1.0, 0.95, 1.05, 0.85, 0.95, 1.1, 1.0}

    Private ReadOnly _maxCells(4, 4) As TextBlock       'Kotak kiri: MAX Hp, MAX Nm, TEMP, TIME, nama
    Private ReadOnly _valCells(4, 9) As TextBlock       'Kotak kanan: nilai pada cursor
    Private ReadOnly _rowBoxes(4, 1) As Border          'Kotak setiap baris, dimalapkan kalau run kosong

    Private ReadOnly _darkBrushes As New Dictionary(Of String, Object)()
    Private Shared ReadOnly _keptFiles(4) As String     'Fail overlay 2-4 diingat bila window ditutup
    Public Sub New()
        InitializeComponent()
        Instance = Me
        For ch = 1 To 4
            runFiles(ch) = ""
            runNumbers(ch) = ""
            runNames(ch) = ""
        Next
        BuildRunTable()
        InitializeChannels()
        ApplyTheme(ThemeManager.IsLightMode)
        AddHandler ThemeManager.ThemeChanged, AddressOf ApplyTheme
        AddHandler Loaded, AddressOf DynoGraphWindow_Loaded
        AddHandler Closed, AddressOf DynoGraphWindow_Closed
        AddHandler KeyDown, AddressOf DynoGraphWindow_KeyDown
        AddHandler MainChartContainer.SizeChanged, AddressOf Chart_SizeChanged
        AddHandler AnalogChartContainer.SizeChanged, AddressOf Chart_SizeChanged
    End Sub

    Private Sub DynoGraphWindow_Loaded(ByVal sender As Object, ByVal e As RoutedEventArgs)
        'Pastikan window muat dalam kawasan kerja skrin
        Dim area As Rect = SystemParameters.WorkArea
        If Me.WindowState = WindowState.Normal AndAlso (Me.Height > area.Height OrElse Me.Width > area.Width) Then
            Me.WindowState = WindowState.Maximized
        End If

        For ch = 2 To 4
            If Not String.IsNullOrEmpty(_keptFiles(ch)) AndAlso Not runActive(ch) Then LoadPullFile(ch, _keptFiles(ch))
        Next
        UpdateHeader()
        LoadCurrentPullData()
        PlotAll()
    End Sub

    Private Sub DynoGraphWindow_Closed(ByVal sender As Object, ByVal e As EventArgs)
        For ch = 2 To 4
            _keptFiles(ch) = runFiles(ch)
        Next
        RemoveHandler ThemeManager.ThemeChanged, AddressOf ApplyTheme
        If Instance Is Me Then Instance = Nothing
    End Sub

    Private Sub Chart_SizeChanged(ByVal sender As Object, ByVal e As SizeChangedEventArgs)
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
        ElseIf SetupModal.Visibility = Visibility.Visible Then
            Return
        ElseIf e.Key = Key.Left OrElse e.Key = Key.OemComma Then
            NudgeCursor(-0.005)
            e.Handled = True
        ElseIf e.Key = Key.Right OrElse e.Key = Key.OemPeriod Then
            NudgeCursor(0.005)
            e.Handled = True
        End If
    End Sub

    Public Sub NudgeCursor(ByVal delta As Double)
        _xmark = Math.Max(0.0, Math.Min(1.0, _xmark + delta))
        UpdateCursorAndStats()
    End Sub

    Public Sub UpdateHeader()
        Try
            If UniDyn.Instance IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(UniDyn.Instance.ShopName) Then
                TxtShopName.Text = UniDyn.Instance.ShopName.Trim().ToUpper()
            Else
                TxtShopName.Text = "YOUR NAME HERE"
            End If
        Catch ex As Exception
        End Try
    End Sub

    ' ------------------------------------------------------------------ Tema

    'Warna tema cerah, sama dengan DynoDashboard.ApplyTheme. Tema gelap = warna asal dalam XAML.
    Private Shared Function LightPalette() As Dictionary(Of String, String)
        Return New Dictionary(Of String, String) From {
            {"PageBg", "#00A0A0"}, {"FrameLine", "#007878"}, {"BannerFg", "#FFFFFF"},
            {"ChartBg", "#FFFFFF"}, {"ChartLine", "#008C8C"}, {"GridLine", "#D7E6EB"},
            {"AxisHp", "#0066CC"}, {"AxisNm", "#CC0000"}, {"AxisX", "#465A69"},
            {"HeadText", "#003C44"}, {"TextMain", "#0F172A"}, {"BoxBg", "#FFFFFF"}, {"PanelBg", "#FFFFFF"},
            {"CursorBrush", "#0F172A"}, {"AfrRef", "#D97706"},
            {"Run1", "#CC0000"}, {"Run2", "#0066CC"}, {"Run3", "#B07800"}, {"Run4", "#7B2FBF"},
            {"BtnBg", "#FFFFFF"}, {"BtnFg", "#003C44"}, {"BtnBorder", "#008888"},
            {"YellowBtnBg", "#FFFCEB"}, {"YellowBtnFg", "#805A00"}, {"YellowBtnBorder", "#D4A000"},
            {"RedBtnBg", "#FFF0F0"}, {"RedBtnFg", "#B4141E"}, {"RedBtnBorder", "#CC0000"},
            {"ModalBackdrop", "#99003F44"}, {"ModalBg", "#FFFFFF"}, {"ModalHeaderFg", "#007878"},
            {"ModalLabelFg", "#3C505A"}, {"InputBg", "#F5FAFB"}, {"InputFg", "#0F172A"}, {"InputBorder", "#96C8CD"}}
    End Function

    Private Sub ApplyTheme(ByVal isLight As Boolean)
        For Each pair In LightPalette()
            If Not _darkBrushes.ContainsKey(pair.Key) Then _darkBrushes(pair.Key) = Me.Resources(pair.Key)
            If isLight Then
                Me.Resources(pair.Key) = New SolidColorBrush(DirectCast(ColorConverter.ConvertFromString(pair.Value), Color))
            Else
                Me.Resources(pair.Key) = _darkBrushes(pair.Key)
            End If
        Next

        If isLight Then
            OuterFrame.Background = New SolidColorBrush(Color.FromRgb(0, 196, 196))
        Else
            OuterFrame.Background = DirectCast(Me.Resources("PerforatedBackground"), Brush)
        End If
    End Sub

    ' ------------------------------------------------------------------ Jadual run

    Private Sub BuildRunTable()
        Dim headGrid As Grid = NewValueGrid()
        For i = 0 To 9
            Dim head As TextBlock = AddCell(headGrid, i, TableHeads(i), "HeadText")
            head.FontStyle = FontStyles.Italic
            head.Padding = New Thickness(0, 0, 3, 0)        'ruang untuk huruf condong
        Next
        Grid.SetRow(headGrid, 0)
        Grid.SetColumn(headGrid, 3)
        RunTable.Children.Add(headGrid)

        Dim leftWidths As Double() = {178, 156, 76, 78, 112}

        For ch = 1 To 4
            Dim num As TextBlock = NewText(ch.ToString(), "Run" & ch.ToString(), 10)
            num.HorizontalAlignment = HorizontalAlignment.Center
            num.VerticalAlignment = VerticalAlignment.Center
            Grid.SetRow(num, ch)
            RunTable.Children.Add(num)

            Dim leftGrid As New Grid()
            For i = 0 To 4
                leftGrid.ColumnDefinitions.Add(New ColumnDefinition() With {.Width = New GridLength(leftWidths(i))})
                _maxCells(ch, i) = NewText("", "Run" & ch.ToString(), 9)
                _maxCells(ch, i).VerticalAlignment = VerticalAlignment.Center
                Dim cell As FrameworkElement = _maxCells(ch, i)
                If i = 4 Then                                       'Nama run panjang: kecilkan, jangan potong
                    cell = New Viewbox() With {
                        .Child = _maxCells(ch, i), .StretchDirection = StretchDirection.DownOnly,
                        .HorizontalAlignment = HorizontalAlignment.Left, .VerticalAlignment = VerticalAlignment.Center}
                End If
                cell.Margin = New Thickness(0, 0, 6, 0)
                Grid.SetColumn(cell, i)
                leftGrid.Children.Add(cell)
            Next
            _rowBoxes(ch, 0) = AddBox(New Viewbox() With {
                       .Child = leftGrid, .StretchDirection = StretchDirection.DownOnly,
                       .HorizontalAlignment = HorizontalAlignment.Left, .Margin = New Thickness(8, 0, 2, 0)}, ch, 1)

            Dim rightGrid As Grid = NewValueGrid()
            For i = 0 To 9
                _valCells(ch, i) = AddCell(rightGrid, i, "", "TextMain")
            Next
            _rowBoxes(ch, 1) = AddBox(rightGrid, ch, 3)
        Next
    End Sub

    'Kotak gaya telemetry main screen: latar gelap, border ikut warna run
    Private Function AddBox(ByVal content As UIElement, ByVal row As Integer, ByVal col As Integer) As Border
        Dim box As New Border() With {
            .BorderThickness = New Thickness(1.3), .CornerRadius = New CornerRadius(5),
            .Margin = New Thickness(0, 2, 0, 2), .Child = content}
        box.SetResourceReference(Border.BorderBrushProperty, "Run" & row.ToString())
        box.SetResourceReference(Border.BackgroundProperty, "BoxBg")
        Grid.SetRow(box, row)
        Grid.SetColumn(box, col)
        RunTable.Children.Add(box)
        Return box
    End Function

    Private Function NewValueGrid() As Grid
        Dim g As New Grid() With {.Margin = New Thickness(4, 0, 4, 0)}
        For i = 0 To 9
            g.ColumnDefinitions.Add(New ColumnDefinition() With {.Width = New GridLength(TableWidths(i), GridUnitType.Star)})
        Next
        Return g
    End Function

    Private Function NewText(ByVal text As String, ByVal brushKey As String, ByVal size As Double) As TextBlock
        Dim t As New TextBlock() With {.Text = text, .FontSize = size, .FontWeight = FontWeights.Bold}
        t.SetResourceReference(TextBlock.FontFamilyProperty, "FontButtonLabels")
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey)
        Return t
    End Function

    'Michroma agak lebar, jadi setiap sel mengecil sendiri kalau ruang tak cukup
    Private Function AddCell(ByVal g As Grid, ByVal col As Integer, ByVal text As String, ByVal brushKey As String) As TextBlock
        Dim t As TextBlock = NewText(text, brushKey, 9)
        Dim fit As New Viewbox() With {
            .Child = t, .StretchDirection = StretchDirection.DownOnly, .Margin = New Thickness(1, 0, 1, 0),
            .HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}
        Grid.SetColumn(fit, col)
        g.Children.Add(fit)
        Return t
    End Function
    ' ------------------------------------------------------------------ Data

    Private Shared Function ChannelNames() As List(Of String)
        Dim names As String() = {
            "Time", "Dyno RPM", "Clamp RPM", "Engine RPM", "Raw Torque", "Total Torque", "Engine Torque (Nm)",
            "Power (kW)", "Power (HP)", "Load", "AFR 1", "AFR 2", "Analog 3", "Analog Temp", "Distance", "Speed (km/h)"}
        Dim list As New List(Of String)()
        For j = 1 To MaxCols
            Dim label As String = ""
            If j <= names.Length Then
                label = names(j - 1)
            ElseIf j = 29 Then
                label = "OBD Lambda"
            ElseIf j = ColVolt Then
                label = "Voltan"
            Else
                label = "OBD " & (j - 16).ToString()
            End If
            list.Add(j.ToString() & ": " & label)
        Next
        Return list
    End Function

    Private Sub InitializeChannels()
        Dim names As List(Of String) = ChannelNames()
        CmbChannelX.ItemsSource = names
        CmbChannelHp.ItemsSource = names
        CmbChannelNm.ItemsSource = names
        CmbChannelAfr.ItemsSource = names
        SyncSetupFields()
    End Sub

    Private Sub SyncSetupFields()
        CmbChannelX.SelectedIndex = _chanX - 1
        CmbChannelHp.SelectedIndex = _chanHp - 1
        CmbChannelNm.SelectedIndex = _chanNm - 1
        CmbChannelAfr.SelectedIndex = _chanAfr - 1
        TxtFilterAvg.Text = FilterValue().ToString()
        TxtScaleAnaRef.Text = TargetAfr().ToString("F1", CultureInfo.InvariantCulture)
        TxtScaleYMax.Text = If(_forcedYmax > 0, _forcedYmax.ToString(CultureInfo.InvariantCulture), "AUTO")
    End Sub

    Private Function FilterValue() As Integer
        If UniDyn.Instance Is Nothing Then Return 0
        Return Math.Max(0, Math.Min(10, CInt(UniDyn.Instance.GraFilt)))
    End Function

    Private Function TargetAfr() As Double
        If UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.AnaRef >= 8.0 AndAlso UniDyn.Instance.AnaRef <= 25.0 Then
            Return UniDyn.Instance.AnaRef
        End If
        Return 12.8
    End Function

    Private Function CountPoints(ByVal ch As Integer) As Integer
        For i = 1 To MaxRows
            If FileDat(ch, i, _chanX) = 0 AndAlso (i > 10 OrElse FileDat(ch, i, ColTime) = 0) Then Return i - 1
        Next
        Return MaxRows
    End Function

    Private Sub ClearRun(ByVal ch As Integer)
        runActive(ch) = False
        runFiles(ch) = ""
        runNumbers(ch) = ""
        runNames(ch) = ""
        runCount(ch) = 0
        For i = 1 To MaxRows
            For j = 1 To MaxCols
                FileDat(ch, i, j) = 0
            Next
        Next
    End Sub

    'Nama run: nama folder fail / RUNn, contoh YAMAHA/RUN2
    Private Shared Function RunName(ByVal path As String, ByVal runNo As String) As String
        Dim folder As String = ""
        Try
            Dim dir As String = System.IO.Path.GetDirectoryName(path)
            If Not String.IsNullOrEmpty(dir) Then folder = New DirectoryInfo(dir).Name.Trim("\"c)
        Catch ex As Exception
        End Try
        Dim run As String = "RUN" & runNo
        Return If(folder = "", run, folder.ToUpper() & "/" & run)
    End Function

    Public Sub LoadCurrentPullData()
        Try
            If UniDyn.Instance Is Nothing Then Return
            Dim dic As Integer = UniDyn.Instance.dic
            If dic < 1 OrElse dic > 4 Then dic = 1

            Dim hasPull As Boolean = (UniDyn.Instance.points > 5 OrElse UniDyn.Instance.pulldata(dic, 10, _chanX) > 0)
            If Not hasPull AndAlso runFiles(1) <> "" Then Return        'Tiada pull baru: kekalkan fail yang dipilih

            ClearRun(1)
            For i = 1 To MaxRows
                For j = 1 To MaxCols
                    FileDat(1, i, j) = UniDyn.Instance.pulldata(dic, i, j)
                Next
            Next

            runCount(1) = CountPoints(1)
            runActive(1) = hasPull AndAlso runCount(1) > 1
            If runActive(1) Then
                runNumbers(1) = UniDyn.Instance.run.ToString()
                runNames(1) = RunName(UniDyn.Instance.runfile, runNumbers(1))
                runIsEcu(1) = UniDyn.Instance.OBDECU
            End If
            _cursorToPeak = True
        Catch ex As Exception
        End Try
    End Sub

    Public Sub LoadPullFile(ByVal ch As Integer, ByVal filePath As String)
        If ch < 1 OrElse ch > 4 Then Return
        If Not File.Exists(filePath) Then Return

        Try
            Dim lines As String() = File.ReadAllLines(filePath)
            If lines.Length < 5 Then
                MessageBox.Show("Fail ni bukan fail pull yang sah.", "Graf", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If

            ClearRun(ch)
            runFiles(ch) = filePath

            'Baris 2: nombor run
            Dim info As String() = lines(1).Split(","c)
            Dim rNum As String = ""
            If info.Length > 1 Then rNum = System.Text.RegularExpressions.Regex.Replace(info(1), "[^0-9]", "")
            runNumbers(ch) = If(rNum = "", ch.ToString(), rNum)
            runNames(ch) = RunName(filePath, runNumbers(ch))

            'Baris 4: tajuk lajur, "VOLT ECU" / "VOLT OBD" tunjuk jenis ECU masa run disimpan
            If lines(3).Contains("VOLT ECU") Then
                runIsEcu(ch) = True
            ElseIf lines(3).Contains("VOLT OBD") Then
                runIsEcu(ch) = False
            Else
                runIsEcu(ch) = (UniDyn.Instance IsNot Nothing AndAlso UniDyn.Instance.OBDECU)
            End If

            Dim idx As Integer = 0
            For row = 4 To lines.Length - 1
                Dim line As String = lines(row).Trim()
                If line = "" OrElse line.StartsWith("END", StringComparison.OrdinalIgnoreCase) Then Exit For
                If idx >= MaxRows Then Exit For
                idx += 1

                Dim cols As String() = line.Split(","c)
                For j = 1 To Math.Min(cols.Length, MaxCols)
                    Dim v As Double = 0
                    Double.TryParse(cols(j - 1).Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, v)
                    FileDat(ch, idx, j) = v
                Next
            Next

            runCount(ch) = CountPoints(ch)
            runActive(ch) = runCount(ch) > 1
            _cursorToPeak = True
            PlotAll()
        Catch ex As Exception
            MessageBox.Show("Gagal baca fail pull: " & ex.Message, "Graf", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    'Data contoh untuk semak paparan tanpa hardware
    Public Sub LoadSamplePreviewData()
        For ch = 1 To 4
            ClearRun(ch)
            Dim peak As Double = {0, 19.4, 18.2, 18.9, 16.8}(ch)
            Dim centre As Double = {0, 9900, 9900, 7700, 9900}(ch)
            Dim idx As Integer = 0
            For rpm As Integer = 4050 To 10250 Step 100
                idx += 1
                Dim d As Double = (rpm - centre) / 6200.0
                Dim hp As Double = peak * (1.0 - 0.75 * d * d * (1 + 0.2 * Math.Abs(d)))
                FileDat(ch, idx, ColTime) = idx * 0.15
                FileDat(ch, idx, ColEngineRpm) = rpm
                FileDat(ch, idx, ColPowerHp) = hp
                FileDat(ch, idx, ColTorqueNm) = hp * 0.9 - (rpm - 7000) / 4000.0
                FileDat(ch, idx, ColAfr) = 13.2 - 0.8 * Math.Sin((rpm - 4000) / 2000.0) + ch * 0.15
                FileDat(ch, idx, 18) = 80 + ch
                FileDat(ch, idx, 19) = 100
                FileDat(ch, idx, 22) = 57
                FileDat(ch, idx, ColVolt) = 13.7
            Next
            runCount(ch) = idx
            runActive(ch) = True
            runIsEcu(ch) = True
            runNumbers(ch) = ch.ToString()
            runNames(ch) = "YAMAHA/RUN" & ch.ToString()
        Next
        _cursorToPeak = True
        PlotAll()
    End Sub

    ' ------------------------------------------------------------------ Lukisan

    Private Shared Function NiceStep(ByVal raw As Double) As Double
        If raw <= 0 Then Return 1
        Dim magnitude As Double = Math.Pow(10, Math.Floor(Math.Log10(raw)))
        For Each m As Double In {1.0, 2.0, 2.5, 5.0, 10.0}
            If m * magnitude >= raw - 0.000001 Then Return m * magnitude
        Next
        Return 10 * magnitude
    End Function

    Private Sub ComputeBounds()
        Dim xMin As Double = Double.MaxValue
        Dim xMax As Double = Double.MinValue
        Dim yMax As Double = 0

        For ch = 1 To 4
            If Not runActive(ch) Then Continue For
            For i = 1 To runCount(ch)
                Dim x As Double = FileDat(ch, i, _chanX)
                If x <= 0 Then Continue For
                If x < xMin Then xMin = x
                If x > xMax Then xMax = x
                yMax = Math.Max(yMax, Math.Max(FileDat(ch, i, _chanHp), FileDat(ch, i, _chanNm)))
            Next
        Next

        If xMax <= xMin Then
            _curXmin = 4000 : _curXmax = 10500 : _curXstep = 500
        Else
            _curXstep = NiceStep((xMax - xMin) / 16.0)
            _curXmin = Math.Floor(xMin / _curXstep) * _curXstep
            _curXmax = Math.Ceiling(xMax / _curXstep) * _curXstep
            If _curXmax <= _curXmin Then _curXmax = _curXmin + _curXstep
        End If

        If _forcedYmax > 0 Then
            _curYmax = _forcedYmax
        Else
            _curYmax = Math.Max(20.0, NiceStep(yMax * 1.02 / 10.0) * 10.0)
        End If
    End Sub

    Private Function MainPlotWidth() As Double
        Return Math.Max(10.0, MainChartContainer.ActualWidth - MarginLeft - MarginRight)
    End Function

    Private Function MainPlotHeight() As Double
        Return Math.Max(10.0, MainChartContainer.ActualHeight - MainTop - MainBottom)
    End Function

    Private Function AfrPlotHeight() As Double
        Return Math.Max(10.0, AnalogChartContainer.ActualHeight - AfrTop - AfrBottom)
    End Function

    Public Sub PlotAll()
        ComputeBounds()
        If _cursorToPeak Then PlaceCursorAtPeak()
        DrawGridAndAxes()
        DrawDataPolylines()
        UpdateRunBoxes()
        UpdateCursorAndStats()
    End Sub

    Private Sub PlaceCursorAtPeak()
        For ch = 1 To 4
            If Not runActive(ch) Then Continue For
            Dim best As Integer = PeakIndex(ch, _chanHp)
            _xmark = Math.Max(0.0, Math.Min(1.0, (FileDat(ch, best, _chanX) - _curXmin) / (_curXmax - _curXmin)))
            _cursorToPeak = False
            Return
        Next
    End Sub

    Private Function PeakIndex(ByVal ch As Integer, ByVal col As Integer) As Integer
        Dim best As Integer = 1
        For i = 2 To runCount(ch)
            If FileDat(ch, i, col) > FileDat(ch, best, col) Then best = i
        Next
        Return best
    End Function

    Private Sub AddLine(ByVal c As Canvas, ByVal x1 As Double, ByVal y1 As Double, ByVal x2 As Double, ByVal y2 As Double)
        Dim l As New Line() With {
            .X1 = Math.Round(x1), .Y1 = Math.Round(y1), .X2 = Math.Round(x2), .Y2 = Math.Round(y2), .StrokeThickness = 1}
        l.SetResourceReference(Shape.StrokeProperty, "GridLine")
        c.Children.Add(l)
    End Sub

    'Label nombor ikut carta main screen; tajuk paksi (title) guna Michroma
    Private Sub AddLabel(ByVal c As Canvas, ByVal text As String, ByVal x As Double, ByVal y As Double, ByVal width As Double,
                         ByVal align As TextAlignment, ByVal brushKey As String, Optional ByVal title As Boolean = False)
        Dim t As New TextBlock() With {
            .Text = text, .Width = width, .TextAlignment = align, .FontSize = If(title, 10.0, 11.0), .FontWeight = FontWeights.Bold}
        If title Then
            t.SetResourceReference(TextBlock.FontFamilyProperty, "FontButtonLabels")
            t.FontStyle = FontStyles.Italic
        End If
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey)
        Canvas.SetLeft(t, x)
        Canvas.SetTop(t, y - 8)
        c.Children.Add(t)
    End Sub
    Private Sub DrawGridAndAxes()
        CanvasMainGrid.Children.Clear()
        CanvasAnalogGrid.Children.Clear()

        Dim plotW As Double = MainPlotWidth()
        Dim hMain As Double = MainPlotHeight()
        Dim hAfr As Double = AfrPlotHeight()
        Dim right As Double = MarginLeft + plotW

        'Garis menegak + label X (dua-dua graf)
        Dim divs As Integer = CInt(Math.Round((_curXmax - _curXmin) / _curXstep))
        For i = 0 To divs
            Dim v As Double = _curXmin + i * _curXstep
            Dim x As Double = MarginLeft + (i / CDbl(divs)) * plotW
            AddLine(CanvasMainGrid, x, MainTop, x, MainTop + hMain + 4)
            AddLine(CanvasAnalogGrid, x, AfrTop, x, AfrTop + hAfr + 4)
            Dim label As String = v.ToString(If(_curXstep < 1, "0.0#", "N0"), CultureInfo.InvariantCulture)
            AddLabel(CanvasMainGrid, label, x - 30, MainTop + hMain + 14, 60, TextAlignment.Center, "AxisX")
            AddLabel(CanvasAnalogGrid, label, x - 30, AfrTop + hAfr + 13, 60, TextAlignment.Center, "AxisX")
        Next

        'Graf utama: skala sama untuk Hp (kiri) dan Nm (kanan)
        For i = 0 To 10
            Dim y As Double = MainTop + hMain - (i / 10.0) * hMain
            Dim label As String = (_curYmax * i / 10.0).ToString("0.#", CultureInfo.InvariantCulture)
            AddLine(CanvasMainGrid, MarginLeft - 4, y, right + 4, y)
            AddLabel(CanvasMainGrid, label, MarginLeft - 40, y, 32, TextAlignment.Right, "AxisHp")
            AddLabel(CanvasMainGrid, label, right + 8, y, 30, TextAlignment.Left, "AxisNm")
        Next
        AddLabel(CanvasMainGrid, "Hp", 3, MainTop + hMain / 2, 28, TextAlignment.Left, "AxisHp", True)
        AddLabel(CanvasMainGrid, "Nm", right + 32, MainTop + hMain / 2, 30, TextAlignment.Left, "AxisNm", True)

        'Graf AFR: 8 hingga 16
        For i = 0 To 5
            Dim y As Double = AfrTop + hAfr - (i / 5.0) * hAfr
            Dim v As Double = AfrMin + (AfrMax - AfrMin) * i / 5.0
            AddLine(CanvasAnalogGrid, MarginLeft - 4, y, right, y)
            AddLabel(CanvasAnalogGrid, v.ToString("0.#", CultureInfo.InvariantCulture), MarginLeft - 40, y, 32, TextAlignment.Right, "AxisHp")
        Next
        AddLabel(CanvasAnalogGrid, "Afr", 2, AfrTop + hAfr / 2, 30, TextAlignment.Left, "AxisHp", True)
        AddLabel(CanvasAnalogGrid, "Afr", right + 14, AfrTop + hAfr / 2, 32, TextAlignment.Left, "AxisHp", True)
    End Sub

    Private Sub DrawDataPolylines()
        Dim plotW As Double = MainPlotWidth()
        Dim hMain As Double = MainPlotHeight()
        Dim hAfr As Double = AfrPlotHeight()

        Dim refNorm As Double = Math.Max(0.0, Math.Min(1.0, (TargetAfr() - AfrMin) / (AfrMax - AfrMin)))
        LineAnalogRef.X1 = MarginLeft
        LineAnalogRef.X2 = MarginLeft + plotW
        LineAnalogRef.Y1 = Math.Round(AfrTop + hAfr - refNorm * hAfr)
        LineAnalogRef.Y2 = LineAnalogRef.Y1

        Dim power As Polyline() = {Nothing, LinePower1, LinePower2, LinePower3, LinePower4}
        Dim torque As Polyline() = {Nothing, LineTorque1, LineTorque2, LineTorque3, LineTorque4}
        Dim analog As Polyline() = {Nothing, LineAnalog1, LineAnalog2, LineAnalog3, LineAnalog4}
        Dim filter As Integer = FilterValue()

        For ch = 1 To 4
            Dim ptsHp As New PointCollection()
            Dim ptsNm As New PointCollection()
            Dim ptsAfr As New PointCollection()

            If runActive(ch) Then
                For i = 1 To runCount(ch)
                    If FileDat(ch, i, _chanX) <= 0 Then Continue For
                    Dim i1 As Integer = Math.Max(1, i - filter)
                    Dim i2 As Integer = Math.Min(runCount(ch), i + filter)
                    Dim sx, sHp, sNm, sAfr As Double
                    sx = 0 : sHp = 0 : sNm = 0 : sAfr = 0
                    For k = i1 To i2
                        sx += FileDat(ch, k, _chanX)
                        sHp += FileDat(ch, k, _chanHp)
                        sNm += FileDat(ch, k, _chanNm)
                        sAfr += FileDat(ch, k, _chanAfr)
                    Next
                    Dim n As Double = i2 - i1 + 1
                    Dim px As Double = MarginLeft + ((sx / n - _curXmin) / (_curXmax - _curXmin)) * plotW
                    ptsHp.Add(New Point(px, MainTop + hMain - Math.Max(0.0, Math.Min(1.0, (sHp / n) / _curYmax)) * hMain))
                    ptsNm.Add(New Point(px, MainTop + hMain - Math.Max(0.0, Math.Min(1.0, (sNm / n) / _curYmax)) * hMain))
                    Dim afr As Double = sAfr / n
                    If afr >= 5.0 AndAlso afr <= 25.0 Then
                        ptsAfr.Add(New Point(px, AfrTop + hAfr - Math.Max(0.0, Math.Min(1.0, (afr - AfrMin) / (AfrMax - AfrMin))) * hAfr))
                    End If
                Next
            End If

            power(ch).Points = ptsHp
            torque(ch).Points = ptsNm
            analog(ch).Points = ptsAfr
        Next
    End Sub

    ' ------------------------------------------------------------------ Cursor + nilai

    Private Sub UpdateRunBoxes()
        Dim boxes As Button() = {Nothing, BoxRun1, BoxRun2, BoxRun3, BoxRun4}
        Dim labels As TextBlock() = {Nothing, TxtRunLabel1, TxtRunLabel2, TxtRunLabel3, TxtRunLabel4}
        For ch = 1 To 4
            boxes(ch).Content = If(runActive(ch), runNames(ch), "")
            labels(ch).Text = "Run-" & If(runActive(ch), runNumbers(ch), "")
            For side = 0 To 1
                _rowBoxes(ch, side).Opacity = If(runActive(ch), 1.0, 0.35)
            Next
        Next
    End Sub

    Private Function HasColumn(ByVal ch As Integer, ByVal col As Integer) As Boolean
        If col <= 0 Then Return False
        For i = 1 To runCount(ch)
            If FileDat(ch, i, col) <> 0 Then Return True
        Next
        Return False
    End Function

    Private Function ValueText(ByVal ch As Integer, ByVal index As Integer, ByVal col As Integer, ByVal fmt As String) As String
        If Not HasColumn(ch, col) Then Return "-"
        Return FileDat(ch, index, col).ToString(fmt, CultureInfo.InvariantCulture)
    End Function

    'Lajur sensor ECU: Kozi dan OBD-II standard simpan pada tempat berbeza
    Private Function TpsColumn(ByVal ch As Integer) As Integer
        Return If(runIsEcu(ch), 19, 26)
    End Function

    Private Function TempColumn(ByVal ch As Integer) As Integer
        Return If(runIsEcu(ch), 18, 19)
    End Function

    Private Function IatColumn(ByVal ch As Integer) As Integer
        Return If(runIsEcu(ch), 0, 24)             'ECU Kozi tak hantar IAT
    End Function

    Private Function MapColumn(ByVal ch As Integer) As Integer
        Return If(runIsEcu(ch), 22, 20)
    End Function

    Private Function VoltColumn(ByVal ch As Integer) As Integer
        If HasColumn(ch, ColVolt) Then Return ColVolt
        Return If(runIsEcu(ch), 21, 0)             'Fail lama ECU Kozi: Vbat pada lajur 21
    End Function

    Private Sub UpdateCursorAndStats()
        Dim plotW As Double = MainPlotWidth()
        Dim px As Double = Math.Round(MarginLeft + _xmark * plotW)
        Dim anyData As Boolean = runActive(1) OrElse runActive(2) OrElse runActive(3) OrElse runActive(4)

        CursorLineMain.X1 = px : CursorLineMain.X2 = px
        CursorLineMain.Y1 = MainTop : CursorLineMain.Y2 = MainTop + MainPlotHeight()
        CursorLineAnalog.X1 = px : CursorLineAnalog.X2 = px
        CursorLineAnalog.Y1 = AfrTop : CursorLineAnalog.Y2 = AfrTop + AfrPlotHeight()
        CursorLineMain.Visibility = If(anyData, Visibility.Visible, Visibility.Hidden)
        CursorLineAnalog.Visibility = CursorLineMain.Visibility

        Dim target As Double = _curXmin + _xmark * (_curXmax - _curXmin)
        Dim ci As CultureInfo = CultureInfo.InvariantCulture

        For ch = 1 To 4
            If Not runActive(ch) Then
                For i = 0 To 4
                    _maxCells(ch, i).Text = ""
                Next
                For i = 0 To 9
                    _valCells(ch, i).Text = ""
                Next
                Continue For
            End If

            'Kotak kiri: nilai maksimum sepanjang run
            Dim iHp As Integer = PeakIndex(ch, _chanHp)
            Dim iNm As Integer = PeakIndex(ch, _chanNm)
            Dim tempCol As Integer = TempColumn(ch)
            Dim duration As Double = FileDat(ch, PeakIndex(ch, ColTime), ColTime)

            SetSymbolText(_maxCells(ch, 0), String.Format(ci, "MAX {0:F1} Hp ", FileDat(ch, iHp, _chanHp)), "@",
                          String.Format(ci, " {0:F1}", FileDat(ch, iHp, _chanX)))
            SetSymbolText(_maxCells(ch, 1), String.Format(ci, "{0:F1} Nm ", FileDat(ch, iNm, _chanNm)), "@",
                          String.Format(ci, " {0:F1}", FileDat(ch, iNm, _chanX)))
            If HasColumn(ch, tempCol) Then
                SetSymbolText(_maxCells(ch, 2), "TEMP " & FileDat(ch, PeakIndex(ch, tempCol), tempCol).ToString("F0", ci), "°", "")
            Else
                _maxCells(ch, 2).Text = "TEMP -"
            End If
            _maxCells(ch, 3).Text = "TIME: " & duration.ToString("F1", ci)
            _maxCells(ch, 4).Text = runNames(ch)

            'Kotak kanan: nilai pada cursor ("-" kalau cursor di luar julat run)
            Dim best As Integer = 1
            Dim bestDiff As Double = Double.MaxValue
            Dim lo As Double = Double.MaxValue
            Dim hi As Double = Double.MinValue
            For i = 1 To runCount(ch)
                Dim x As Double = FileDat(ch, i, _chanX)
                lo = Math.Min(lo, x)
                hi = Math.Max(hi, x)
                If Math.Abs(x - target) < bestDiff Then
                    bestDiff = Math.Abs(x - target)
                    best = i
                End If
            Next
            Dim slack As Double = (_curXmax - _curXmin) * 0.01

            If target < lo - slack OrElse target > hi + slack Then
                For i = 0 To 9
                    _valCells(ch, i).Text = "-"
                Next
                Continue For
            End If

            _valCells(ch, 0).Text = FileDat(ch, best, _chanX).ToString("F1", ci)
            _valCells(ch, 1).Text = FileDat(ch, best, _chanHp).ToString("F1", ci)
            _valCells(ch, 2).Text = FileDat(ch, best, _chanNm).ToString("F1", ci)
            _valCells(ch, 3).Text = ValueText(ch, best, _chanAfr, "F1")
            _valCells(ch, 4).Text = ValueText(ch, best, TpsColumn(ch), "F0")
            _valCells(ch, 5).Text = ValueText(ch, best, tempCol, "F0")
            _valCells(ch, 6).Text = ValueText(ch, best, IatColumn(ch), "F0")
            _valCells(ch, 7).Text = ValueText(ch, best, MapColumn(ch), "F0")
            _valCells(ch, 8).Text = ValueText(ch, best, VoltColumn(ch), "F1")
            _valCells(ch, 9).Text = FileDat(ch, best, ColTime).ToString("F1", ci)
        Next
    End Sub

    'Michroma lukis "@" dan simbol darjah jadi tompok pada saiz kecil, jadi simbol guna Segoe UI
    Private Shared Sub SetSymbolText(ByVal t As TextBlock, ByVal before As String, ByVal symbol As String, ByVal after As String)
        t.Inlines.Clear()
        t.Inlines.Add(New System.Windows.Documents.Run(before))
        t.Inlines.Add(New System.Windows.Documents.Run(symbol) With {.FontFamily = New FontFamily("Segoe UI"), .FontSize = t.FontSize + 1.5})
        t.Inlines.Add(New System.Windows.Documents.Run(after))
    End Sub

    ' ------------------------------------------------------------------ Mouse

    Private Sub Chart_MouseLeftButtonDown(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        _isDraggingCursor = True
        DirectCast(sender, UIElement).CaptureMouse()
        HandleCursorMove(e.GetPosition(MainChartContainer).X)
    End Sub

    Private Sub Chart_MouseMove(ByVal sender As Object, ByVal e As MouseEventArgs)
        If _isDraggingCursor AndAlso e.LeftButton = MouseButtonState.Pressed Then
            HandleCursorMove(e.GetPosition(MainChartContainer).X)
        End If
    End Sub

    Private Sub Chart_MouseLeftButtonUp(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        _isDraggingCursor = False
        DirectCast(sender, UIElement).ReleaseMouseCapture()
    End Sub

    Private Sub HandleCursorMove(ByVal mouseX As Double)
        _xmark = Math.Max(0.0, Math.Min(1.0, (mouseX - MarginLeft) / MainPlotWidth()))
        UpdateCursorAndStats()
    End Sub

    ' ------------------------------------------------------------------ Butang

    Private Sub BtnExit_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Me.Hide()
    End Sub

    Private Sub RunBox_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Dim ch As Integer = Integer.Parse(DirectCast(sender, Button).Tag.ToString())
        Dim ofd As New Microsoft.Win32.OpenFileDialog()
        ofd.Filter = "CSV Dyno Pull Files (*.csv)|*.csv|All Files (*.*)|*.*"
        ofd.Title = "Pilih fail pull untuk graf " & ch.ToString()
        If ofd.ShowDialog(Me) = True Then LoadPullFile(ch, ofd.FileName)
    End Sub

    Private Sub RunBox_RightClick(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        Dim ch As Integer = Integer.Parse(DirectCast(sender, Button).Tag.ToString())
        ClearRun(ch)
        If ch = 1 Then LoadCurrentPullData()
        PlotAll()
        e.Handled = True
    End Sub

    Private Sub BtnClearOverlays_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        For ch = 2 To 4
            ClearRun(ch)
        Next
        PlotAll()
    End Sub

    Private Sub BtnExportJpg_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim sfd As New Microsoft.Win32.SaveFileDialog()
            sfd.Filter = "JPEG Image (*.jpg)|*.jpg"
            sfd.FileName = "DynoPull_Run" & runNumbers(1) & "_" & DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".jpg"
            sfd.Title = "Save Graph Screenshot"

            If sfd.ShowDialog(Me) = True Then
                SaveJpg(sfd.FileName)
                MessageBox.Show("Graf disimpan ke:" & vbCrLf & sfd.FileName, "Graf", MessageBoxButton.OK, MessageBoxImage.Information)
            End If
        Catch ex As Exception
            MessageBox.Show("Gagal simpan JPG: " & ex.Message, "Graf", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Public Sub SaveJpg(ByVal filePath As String)
        Dim rtb As New RenderTargetBitmap(CInt(RootGrid.ActualWidth), CInt(RootGrid.ActualHeight), 96, 96, PixelFormats.Pbgra32)
        rtb.Render(RootGrid)
        Dim encoder As New JpegBitmapEncoder()
        encoder.QualityLevel = 98
        encoder.Frames.Add(BitmapFrame.Create(rtb))
        Using fs As New FileStream(filePath, FileMode.Create)
            encoder.Save(fs)
        End Using
    End Sub

    'Cetakan jimat ink: latar putih untuk kedua-dua tema, tanpa butang. Paparan dipulihkan lepas gambar siap.
    Public Function RenderPrintImage(ByVal dpiScale As Double) As BitmapSource
        Dim palette As Dictionary(Of String, String) = LightPalette()
        For Each key As String In New String() {"PageBg", "ChartBg", "BoxBg", "PanelBg", "InputBg"}
            palette(key) = "#FFFFFF"
        Next
        palette("BannerFg") = "#0F172A"
        palette("FrameLine") = "#94A3B8"
        palette("ChartLine") = "#94A3B8"

        Dim buttons As Button() = {BtnPrint, BtnExportJpg, BtnExportReport, BtnSetup, BtnExit, BtnClearOverlays}
        Dim screenLogo As ImageSource = ImgSideLogo.Source
        Dim logoEffect As System.Windows.Media.Effects.Effect = ImgSideLogo.Effect
        Try
            For Each pair In palette
                Me.Resources(pair.Key) = New SolidColorBrush(DirectCast(ColorConverter.ConvertFromString(pair.Value), Color))
            Next
            OuterFrame.Background = Brushes.White
            ImgSideLogo.Source = ImgWatermark.Source      'logo bergaris gelap, nampak atas kertas putih
            ImgSideLogo.Effect = Nothing
            For Each b As Button In buttons
                b.Visibility = Visibility.Hidden
            Next
            RootGrid.UpdateLayout()

            Dim rtb As New RenderTargetBitmap(CInt(RootGrid.ActualWidth * dpiScale), CInt(RootGrid.ActualHeight * dpiScale),
                                              96 * dpiScale, 96 * dpiScale, PixelFormats.Pbgra32)
            rtb.Render(RootGrid)
            Return rtb
        Finally
            ApplyTheme(ThemeManager.IsLightMode)
            ImgSideLogo.Source = screenLogo
            ImgSideLogo.Effect = logoEffect
            For Each b As Button In buttons
                b.Visibility = Visibility.Visible
            Next
            RootGrid.UpdateLayout()
        End Try
    End Function

    Private Sub BtnPrint_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim printDlg As New PrintDialog()
            If printDlg.ShowDialog() = True Then
                Dim image As BitmapSource = RenderPrintImage(2.5)
                'Kecilkan ikut saiz kertas supaya graf tak terpotong, letak di tengah
                Dim pageW As Double = printDlg.PrintableAreaWidth
                Dim pageH As Double = printDlg.PrintableAreaHeight
                Dim scale As Double = Math.Min(pageW / image.Width, pageH / image.Height)
                Dim w As Double = image.Width * scale
                Dim h As Double = image.Height * scale
                Dim page As New DrawingVisual()
                Using dc As DrawingContext = page.RenderOpen()
                    dc.DrawImage(image, New Rect((pageW - w) / 2, (pageH - h) / 2, w, h))
                End Using
                printDlg.PrintVisual(page, "DYNOMAS Power & Torque Graph")
            End If
        Catch ex As Exception
            MessageBox.Show("Printing Error: " & ex.Message, "Print Failed", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Sub BtnExportReport_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            Dim first As Integer = 0
            For ch = 1 To 4
                If runActive(ch) Then first = ch : Exit For
            Next
            If first = 0 Then
                MessageBox.Show("Tiada data run untuk dibuat report.", "Graf", MessageBoxButton.OK, MessageBoxImage.Information)
                Return
            End If

            Dim sfd As New Microsoft.Win32.SaveFileDialog()
            sfd.Filter = "CSV Pull Report (*.csv)|*.csv"
            sfd.FileName = "DynoReport_Run" & runNumbers(first) & "_" & DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".csv"
            sfd.Title = "Export Test Summary Report"

            If sfd.ShowDialog(Me) = True Then
                Dim ci As CultureInfo = CultureInfo.InvariantCulture
                Using sw As New StreamWriter(sfd.FileName)
                    sw.WriteLine("DYNOMAS Dynamometer Pull Report")
                    sw.WriteLine("Shop: " & TxtShopName.Text & ", Date: " & DateTime.Now.ToString("g"))
                    For ch = 1 To 4
                        If Not runActive(ch) Then Continue For
                        Dim iHp As Integer = PeakIndex(ch, _chanHp)
                        Dim iNm As Integer = PeakIndex(ch, _chanNm)
                        sw.WriteLine(String.Format(ci, "{0}, Peak {1:F1} Hp @ {2:F0} RPM, Peak {3:F1} Nm @ {4:F0} RPM",
                                                   runNames(ch), FileDat(ch, iHp, _chanHp), FileDat(ch, iHp, _chanX),
                                                   FileDat(ch, iNm, _chanNm), FileDat(ch, iNm, _chanX)))
                    Next
                    sw.WriteLine()
                    sw.WriteLine("Data: " & runNames(first))
                    sw.WriteLine(String.Join(",", ChannelNames()))
                    For i = 1 To runCount(first)
                        Dim vals(MaxCols - 1) As String
                        For j = 1 To MaxCols
                            vals(j - 1) = FileDat(first, i, j).ToString("F2", ci)
                        Next
                        sw.WriteLine(String.Join(",", vals))
                    Next
                End Using
                MessageBox.Show("Report disimpan ke:" & vbCrLf & sfd.FileName, "Graf", MessageBoxButton.OK, MessageBoxImage.Information)
            End If
        Catch ex As Exception
            MessageBox.Show("Export Error: " & ex.Message, "Report Failed", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    ' ------------------------------------------------------------------ Setup

    Public Sub OpenSetupModal()
        SyncSetupFields()
        SetupModal.Visibility = Visibility.Visible
    End Sub

    Public Sub CloseSetupModal()
        SetupModal.Visibility = Visibility.Collapsed
    End Sub

    Private Sub BtnSetup_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        OpenSetupModal()
    End Sub

    Private Sub BtnCloseSetup_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        CloseSetupModal()
    End Sub

    Private Sub SetupModal_BackdropClick(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        CloseSetupModal()
    End Sub

    Private Sub SetupModal_CardClick(ByVal sender As Object, ByVal e As MouseButtonEventArgs)
        e.Handled = True
    End Sub

    Private Sub BtnApplySetup_Click(ByVal sender As Object, ByVal e As RoutedEventArgs)
        Try
            _chanX = CmbChannelX.SelectedIndex + 1
            _chanHp = CmbChannelHp.SelectedIndex + 1
            _chanNm = CmbChannelNm.SelectedIndex + 1
            _chanAfr = CmbChannelAfr.SelectedIndex + 1

            Dim newFilter As Integer
            If UniDyn.Instance IsNot Nothing AndAlso Integer.TryParse(TxtFilterAvg.Text.Trim(), newFilter) Then
                UniDyn.Instance.GraFilt = Math.Max(0, Math.Min(10, newFilter))
            End If

            Dim newRef As Double
            If UniDyn.Instance IsNot Nothing AndAlso Double.TryParse(TxtScaleAnaRef.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, newRef) Then
                UniDyn.Instance.AnaRef = CSng(newRef)
            End If

            Dim newMax As Double
            If Double.TryParse(TxtScaleYMax.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, newMax) AndAlso newMax > 0 Then
                _forcedYmax = newMax
            Else
                _forcedYmax = 0
            End If

            For ch = 1 To 4
                If runActive(ch) Then runCount(ch) = CountPoints(ch)
            Next

            CloseSetupModal()
            _cursorToPeak = True
            PlotAll()
        Catch ex As Exception
            MessageBox.Show("Error applying settings: " & ex.Message, "Settings Error", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

End Class
