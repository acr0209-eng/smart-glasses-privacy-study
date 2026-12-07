#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

public sealed class QuestKeyboardManifest : IPostGenerateGradleAndroidProject {
    const string Namespace="http://schemas.android.com/apk/res/android";
    const string KeyboardFeature="oculus.software.overlay_keyboard";
    public int callbackOrder=>100;

    public void OnPostGenerateGradleAndroidProject(string projectPath) {
        var path=Path.Combine(projectPath,"src","main","AndroidManifest.xml");
        var manifest=new XmlDocument();
        manifest.Load(path);
        var root=manifest.DocumentElement;
        Add(root,"uses-feature",KeyboardFeature);
        Add(root,"uses-feature","oculus.software.handtracking");
        Add(root,"uses-permission","com.oculus.permission.HAND_TRACKING");
        manifest.Save(path);
    }
    static void Add(XmlElement root,string tag,string name) {
        foreach(XmlElement element in root.SelectNodes(tag))
            if(element.GetAttribute("name",Namespace)==name)return;
        var elementToAdd=root.OwnerDocument.CreateElement(tag);
        elementToAdd.SetAttribute("name",Namespace,name);
        if(tag=="uses-feature")elementToAdd.SetAttribute("required",Namespace,"false");
        root.InsertBefore(elementToAdd,root.SelectSingleNode("application"));
    }
}
#endif
