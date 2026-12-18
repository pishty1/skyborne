#if UNITY_EDITOR
using System.IO;
using UnityEngine;

// Editor capture of the listener mix, including the dialogue and the moving car.
public sealed class RoadTakeAudio : MonoBehaviour
{
    readonly object gate = new();
    BinaryWriter output;
    public void Begin(string path)
    {
        lock(gate) output=new BinaryWriter(File.Create(path));
    }
    public void Finish()
    {
        lock(gate) { output?.Dispose(); output=null; }
    }
    void OnAudioFilterRead(float[] data,int channels)
    {
        lock(gate)
        {
            if(output==null) return;
            for(int i=0;i<data.Length;i+=channels)
            {
                output.Write(data[i]);
                output.Write(data[i+Mathf.Min(1,channels-1)]);
            }
        }
    }
    void OnDestroy() => Finish();
}
#endif
