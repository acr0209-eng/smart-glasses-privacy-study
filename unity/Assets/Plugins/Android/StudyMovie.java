package org.fieldstudy.glassesstudy;

import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.media.MediaMuxer;
import java.io.IOException;
import java.nio.ByteBuffer;

/** Encodes the audience camera only, using the same geometry and time base as the Windows player. */
public final class StudyMovie {
    private static final int WIDTH = 1280;
    private static final int HEIGHT = 720;
    private static final int FPS = 30;
    private static final int LUMA = WIDTH * HEIGHT;
    private static final String AVC = "video/avc";
    private final MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
    private final byte[] luma = new byte[LUMA];
    private final byte[] blue = new byte[LUMA / 4];
    private final byte[] red = new byte[LUMA / 4];
    private MediaCodec codec;
    private MediaMuxer muxer;
    private int track = -1;
    private int frame;
    private int written;
    private boolean started;

    public StudyMovie(String path) throws IOException {
        try {
            MediaFormat format = MediaFormat.createVideoFormat(AVC, WIDTH, HEIGHT);
            format.setInteger(MediaFormat.KEY_COLOR_FORMAT,
                    MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
            format.setInteger(MediaFormat.KEY_BIT_RATE, 2500000);
            format.setInteger(MediaFormat.KEY_FRAME_RATE, FPS);
            format.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1);
            format.setInteger(MediaFormat.KEY_COLOR_STANDARD, MediaFormat.COLOR_STANDARD_BT709);
            format.setInteger(MediaFormat.KEY_COLOR_RANGE, MediaFormat.COLOR_RANGE_LIMITED);
            codec = MediaCodec.createEncoderByType(AVC);
            codec.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
            muxer = new MediaMuxer(path, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            codec.start();
        } catch (IOException | RuntimeException failure) {
            close();
            throw failure;
        }
    }

    public void append(byte[] rgba) {
        // Unity's ReadPixels returns the bottom row first. Video rows are top-first.
        for (int y = 0; y < HEIGHT; y += 2) {
            int sourceRow = (HEIGHT - 1 - y) * WIDTH * 4;
            for (int x = 0; x < WIDTH; x += 2) {
                int rSum = 0, gSum = 0, bSum = 0;
                for (int row = 0; row < 2; row++) {
                    int source = sourceRow - row * WIDTH * 4 + x * 4;
                    for (int col = 0; col < 2; col++, source += 4) {
                        int r = rgba[source] & 255, g = rgba[source + 1] & 255, b = rgba[source + 2] & 255;
                        luma[(y + row) * WIDTH + x + col] = (byte) (16 + ((47*r + 157*g + 16*b + 128) >> 8));
                        rSum += r;
                        gSum += g;
                        bSum += b;
                    }
                }
                int chroma = (y / 2) * (WIDTH / 2) + x / 2;
                blue[chroma] = (byte) (128 + ((-26*rSum - 87*gSum + 112*bSum + 512) >> 10));
                red[chroma] = (byte) (128 + ((112*rSum - 102*gSum - 10*bSum + 512) >> 10));
            }
        }
        appendPrevious();
    }

    public void appendPrevious() {
        int index = acquireInput();
        Image image = codec.getInputImage(index);
        if (image == null) throw new IllegalStateException("AVC encoder did not provide writable YUV planes");
        Image.Plane[] planes = image.getPlanes();
        copyPlane(planes[0], luma, WIDTH, HEIGHT);
        copyPlane(planes[1], blue, WIDTH / 2, HEIGHT / 2);
        copyPlane(planes[2], red, WIDTH / 2, HEIGHT / 2);
        // Queueing invalidates the image and returns its buffer to the codec.
        codec.queueInputBuffer(index, 0, LUMA * 3 / 2, timestamp(), 0);
        frame++;
        drain(0);
    }

    private static void copyPlane(Image.Plane plane, byte[] data, int width, int height) {
        ByteBuffer target = plane.getBuffer();
        int start = target.position();
        int rowStride = plane.getRowStride();
        int pixelStride = plane.getPixelStride();
        for (int row = 0; row < height; row++) {
            int destination = start + row * rowStride;
            int source = row * width;
            if (pixelStride == 1) {
                target.position(destination);
                target.put(data, source, width);
            } else {
                for (int column = 0; column < width; column++)
                    target.put(destination + column * pixelStride, data[source + column]);
            }
        }
    }

    private long timestamp() {
        return frame * 1000000L / FPS;
    }

    private int acquireInput() {
        for (int retry = 0; retry < 100; retry++) {
            drain(0);
            int index = codec.dequeueInputBuffer(10000);
            if (index >= 0) return index;
        }
        throw new IllegalStateException("Timed out waiting for an AVC input buffer");
    }

    private boolean drain(long timeoutUs) {
        while (true) {
            int index = codec.dequeueOutputBuffer(info, timeoutUs);
            if (index == MediaCodec.INFO_TRY_AGAIN_LATER) return false;
            if (index == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                track = muxer.addTrack(codec.getOutputFormat());
                muxer.start();
                started = true;
                continue;
            }
            if (index < 0) continue;
            boolean eos = (info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0;
            try {
                if (info.size > 0 && (info.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) == 0) {
                    ByteBuffer buffer = codec.getOutputBuffer(index);
                    if (buffer == null || track < 0) throw new IllegalStateException("Incomplete AVC output");
                    buffer.position(info.offset);
                    buffer.limit(info.offset + info.size);
                    muxer.writeSampleData(track, buffer, info);
                    written++;
                }
            } finally {
                codec.releaseOutputBuffer(index, false);
            }
            if (eos) return true;
        }
    }

    public void finish() {
        codec.queueInputBuffer(acquireInput(), 0, 0, timestamp(), MediaCodec.BUFFER_FLAG_END_OF_STREAM);
        try {
            for (int retry = 0; retry < 250; retry++) {
                if (drain(20000)) {
                    if (written != frame) throw new IllegalStateException("Unexpected AVC frame count");
                    muxer.stop();
                    started = false;
                    return;
                }
            }
            throw new IllegalStateException("Timed out finishing AVC output");
        } finally {
            close();
        }
    }

    public void close() {
        if (codec != null) {
            try { codec.release(); } catch (RuntimeException ignored) { }
            codec = null;
        }
        if (muxer != null) {
            try { if (started) muxer.stop(); } catch (RuntimeException ignored) { }
            try { muxer.release(); } catch (RuntimeException ignored) { }
            muxer = null;
            started = false;
        }
    }
}
