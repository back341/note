Option Explicit

Dim fso, sh, baseDir, exeName, cmd
Set fso = CreateObject("Scripting.FileSystemObject")
Set sh = CreateObject("WScript.Shell")

baseDir = fso.GetParentFolderName(WScript.ScriptFullName)
exeName = ChrW(&H684C) & ChrW(&H9762) & ChrW(&H4FBF) & ChrW(&H7B7E) & ".exe"

sh.CurrentDirectory = baseDir
cmd = Chr(34) & baseDir & "\" & exeName & Chr(34)
sh.Run cmd, 1, False
