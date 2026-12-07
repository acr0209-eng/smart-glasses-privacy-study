package org.fieldstudy.glassesstudy;

import android.content.Context;
import android.media.AudioAttributes;
import android.media.MediaPlayer;
import android.util.Log;
import com.unity3d.player.UnityPlayer;
import java.io.*;

public final class StudySound {
    private static MediaPlayer player;
    public static synchronized void stop() {
        if (player != null) { player.release(); player = null; }
    }
    public static synchronized boolean play(String name, boolean loop, float volume) {
        stop();
        try {
            Context ctx = UnityPlayer.currentActivity;
            File file = new File(ctx.getCacheDir(), name + ".wav");
            try (InputStream in = ctx.getAssets().open("StudySound/" + name + ".wav");
                 FileOutputStream out = new FileOutputStream(file)) {
                byte[] bytes = new byte[16384];
                int n;
                while ((n = in.read(bytes)) != -1) out.write(bytes, 0, n);
            }
            player = new MediaPlayer();
            player.setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA)
                .setContentType(loop ? AudioAttributes.CONTENT_TYPE_MUSIC : AudioAttributes.CONTENT_TYPE_SPEECH).build());
            player.setDataSource(file.getAbsolutePath());
            player.setLooping(loop);
            player.setVolume(volume, volume);
            player.prepare();
            player.start();
            Log.i("StudySound", name + " playing=" + player.isPlaying() + " durationMs=" + player.getDuration());
            return player.isPlaying();
        } catch (Exception ex) { Log.e("StudySound","Playback failed",ex); stop(); return false; }
    }
}
