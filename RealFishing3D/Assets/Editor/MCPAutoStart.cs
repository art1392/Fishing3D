using UnityEditor;
using UnityEngine;
using System.Diagnostics;
using System.IO;

[InitializeOnLoad]
public static class MCPAutoStart
{
    private static Process serverProcess;
    private static bool watching;

    static MCPAutoStart()
    {
        EditorApplication.update += OnEditorUpdate;
    }

    static void OnEditorUpdate()
    {
        if (serverProcess != null && !serverProcess.HasExited) return;

        string cmdFile = Path.Combine(
            Application.dataPath, "..",
            "Library", "MCPForUnity", "TerminalScripts", "mcp-terminal.cmd"
        );

        if (!File.Exists(cmdFile))
        {
            if (!watching)
            {
                watching = true;
                UnityEngine.Debug.Log("MCP AutoStart: waiting for mcp-terminal.cmd...");
            }
            return;
        }

        watching = false;

        string[] lines = File.ReadAllLines(cmdFile);
        if (lines.Length < 3) return;

        string cmdLine = lines[2].Replace("\r", "").Replace("\n", "");
        string fixedLine = cmdLine.Replace("C:\\Users\\Артем\\", "C:\\Users\\328F~1\\");

        UnityEngine.Debug.Log("MCP AutoStart: starting server...");

        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c {fixedLine}",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Application.dataPath
        };

        serverProcess = new Process { StartInfo = startInfo };
        serverProcess.OutputDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) UnityEngine.Debug.Log($"[MCP] {e.Data}"); };
        serverProcess.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) UnityEngine.Debug.LogWarning($"[MCP] {e.Data}"); };

        if (serverProcess.Start())
        {
            serverProcess.BeginOutputReadLine();
            serverProcess.BeginErrorReadLine();
            UnityEngine.Debug.Log("MCP server connected");
        }
    }
}
