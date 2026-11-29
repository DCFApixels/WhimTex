using UnityEditor;

// Explicit diagnostic entry: invoke only while the Editor is idle, then wait for reload.
public static class StorageDomainReload
{
    const string Marker = "WhimTex.StorageColdMeasurement.ReloadMarker";
    public static string State() => "domain=" + System.AppDomain.CurrentDomain.Id + "; marker=" +
        (System.AppDomain.CurrentDomain.GetData(Marker) ?? "<cleared>") + "; log=" + UnityEngine.Application.consoleLogPath;
    public static string Run()
    {
        System.AppDomain.CurrentDomain.SetData(Marker, System.Guid.NewGuid().ToString("N"));
        EditorUtility.RequestScriptReload();
        return "Queued one public script-domain reload for a first-use storage measurement; " + State();
    }
}
