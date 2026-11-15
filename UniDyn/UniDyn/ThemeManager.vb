Imports System
Imports System.IO
Imports Microsoft.Win32

''' <summary>
''' Centralized Theme Manager for DynoMAS.
''' Supports:
''' - Dark Mode (Default): Modern Cyberpunk Motorsport Dark Theme
''' - Classic Teal Light Mode (Option B): Nostalgic DynoMAS v25 Vibrant Teal & White High-Contrast Theme
''' </summary>
Public Class ThemeManager

    Public Shared Event ThemeChanged(ByVal isLight As Boolean)

    Private Shared _isLightMode As Boolean = False
    Private Const REG_KEY As String = "Software\KZR\Dynomas"
    Private Const REG_VAL As String = "Theme"
    Private Const CONFIG_PATH As String = "C:\Dynomas\Theme.cfg"

    Shared Sub New()
        LoadPreference()
    End Sub

    Public Shared Property IsLightMode As Boolean
        Get
            Return _isLightMode
        End Get
        Set(ByVal value As Boolean)
            If _isLightMode <> value Then
                _isLightMode = value
                SavePreference()
                RaiseEvent ThemeChanged(_isLightMode)
            End If
        End Set
    End Property

    Public Shared Sub ToggleTheme()
        IsLightMode = Not _isLightMode
    End Sub

    Public Shared Sub LoadPreference()
        Try
            ' 1. Check Registry first
            Using key As RegistryKey = Registry.CurrentUser.OpenSubKey(REG_KEY, False)
                If key IsNot Nothing Then
                    Dim val As Object = key.GetValue(REG_VAL, Nothing)
                    If val IsNot Nothing Then
                        _isLightMode = val.ToString().Equals("Light", StringComparison.OrdinalIgnoreCase)
                        Return
                    End If
                End If
            End Using

            ' 2. Fallback to local config file if registry not present
            If File.Exists(CONFIG_PATH) Then
                Dim text As String = File.ReadAllText(CONFIG_PATH).Trim()
                _isLightMode = text.Equals("Light", StringComparison.OrdinalIgnoreCase)
                Return
            End If
        Catch
            _isLightMode = False
        End Try
    End Sub

    Public Shared Sub SavePreference()
        Try
            ' 1. Save to Registry
            Using key As RegistryKey = Registry.CurrentUser.CreateSubKey(REG_KEY)
                If key IsNot Nothing Then
                    key.SetValue(REG_VAL, If(_isLightMode, "Light", "Dark"), RegistryValueKind.String)
                End If
            End Using
        Catch
        End Try

        Try
            ' 2. Also save to C:\Dynomas\Theme.cfg
            If Not Directory.Exists("C:\Dynomas") Then
                Directory.CreateDirectory("C:\Dynomas")
            End If
            File.WriteAllText(CONFIG_PATH, If(_isLightMode, "Light", "Dark"))
        Catch
        End Try
    End Sub

End Class
