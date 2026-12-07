using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace FieldStudy {
    public sealed class Movie : IDisposable {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject encoder;
        sbyte[] pixels;
#else
        [DllImport("StudyEncoder", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int open_movie(string path);
        [DllImport("StudyEncoder")] static extern int write_frame(IntPtr pixels);
        [DllImport("StudyEncoder")] static extern int close_movie(int finalize);
        byte[] pixels;
        GCHandle pin;
        bool open;
#endif
        readonly Gallery gallery;
        readonly Observation record;
        readonly string partial, final;
        Texture2D readback;
        public int Frame {get;private set;}
        public Movie(Gallery gallery,Observation record,string folder) {
            this.gallery=gallery;this.record=record;
            final=Path.Combine(folder,record.trial.clip+".mp4");
            partial=Path.Combine(folder,record.trial.clip+".partial.mp4");
            if(File.Exists(partial)) File.Delete(partial);
            try {
#if UNITY_ANDROID && !UNITY_EDITOR
                encoder=new AndroidJavaObject("org.fieldstudy.glassesstudy.StudyMovie",partial);
                pixels=new sbyte[1280*720*4];
#else
                Check(open_movie(partial)); open=true;
                pixels=new byte[1280*720*4]; pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
#endif
                readback=new Texture2D(1280,720,TextureFormat.RGBA32,false);
            } catch {Dispose();throw;}
        }
        static void Check(int result) {
            if(result<0) throw new IOException("Windows 영상 인코더 오류 0x"+result.ToString("X8"));
        }
        public void Step() {
            Vector2 p=new Vector2(record.yaw[Frame],record.pitch[Frame]);
            bool changed=Frame==0 || p.x!=record.yaw[Frame-1] || p.y!=record.pitch[Frame-1];
            bool tracked=record.stereo_capture!=null && record.stereo_capture.Length==Protocol.Frames;
            if(tracked && !changed)changed=!record.stereo_capture[Frame].Equals(record.stereo_capture[Frame-1]);
            if(changed) {
                gallery.SetPose(p);
                if(tracked)record.stereo_capture[Frame].Apply(gallery.Camera.transform);
                gallery.Camera.Render();
                var prev=RenderTexture.active;
                try {
                    RenderTexture.active=gallery.Surface;
                    readback.ReadPixels(new Rect(0,0,1280,720),0,0,false);
#if UNITY_ANDROID && !UNITY_EDITOR
                    readback.GetRawTextureData<sbyte>().CopyTo(pixels);
#else
                    readback.GetRawTextureData<byte>().CopyTo(pixels);
#endif
                } finally {RenderTexture.active=prev;}
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if(changed) encoder.Call("append",pixels);
            else encoder.Call("appendPrevious");
#else
            Check(write_frame(pin.AddrOfPinnedObject()));
#endif
            Frame++;
            if(Frame==Protocol.Frames) {
#if UNITY_ANDROID && !UNITY_EDITOR
                encoder.Call("finish");
#else
                int result=close_movie(1);open=false;Check(result);
#endif
                File.Move(partial,final);
            }
        }
        public void Dispose() {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(encoder!=null) {
                try {encoder.Call("close");}
                finally {encoder.Dispose();encoder=null;}
            }
#else
            if(open) {close_movie(0);open=false;}
            if(pin.IsAllocated) pin.Free();
#endif
            if(readback) UnityEngine.Object.Destroy(readback);
            if(File.Exists(partial)) File.Delete(partial);
        }
    }
}
