package com.hxtend.rtsp;

import android.content.Context;
import android.media.AudioAttributes;
import android.media.MediaPlayer;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.view.SurfaceHolder;
import android.view.SurfaceView;

import java.io.IOException;

/**
 * Lightweight RTSP view for Unity/XREAL. Android's media framework owns the
 * RTSP session and renders decoded frames directly to this SurfaceView; frames
 * never pass through Unity textures or the Unity CPU/GPU upload path.
 *
 * All MediaPlayer and SurfaceHolder state is serialized on Android's UI thread.
 */
public final class HxtendRtspTextureView extends SurfaceView implements SurfaceHolder.Callback {
    private static final String TAG = "HxtendRTSP";
    private static final long FIRST_RETRY_DELAY_MS = 250L;
    private static final long MAX_RETRY_DELAY_MS = 2500L;
    private static final long STABLE_PLAYBACK_RESET_MS = 15000L;

    private final Handler mainHandler = new Handler(Looper.getMainLooper());
    private String pendingUrl = "";
    private MediaPlayer mediaPlayer;
    private Runnable retryRunnable;
    private Runnable stablePlaybackRunnable;
    private boolean surfaceReady;
    private volatile boolean hasVideoFrame;
    private volatile boolean releaseRequested;
    private boolean released;
    private int generation;
    private int retryCount;

    public HxtendRtspTextureView(Context context) {
        super(context);
        setBackgroundColor(android.graphics.Color.TRANSPARENT);
        setKeepScreenOn(false);
        setFocusable(false);
        setZOrderMediaOverlay(true);
        getHolder().addCallback(this);
    }

    public void start(String url) {
        final String nextUrl = url == null ? "" : url.trim();
        mainHandler.post(() -> {
            if (released || releaseRequested) {
                return;
            }

            if (!nextUrl.equals(pendingUrl)) {
                pendingUrl = nextUrl;
                hasVideoFrame = false;
                retryCount = 0;
                generation++;
                cancelRetry();
                releasePlayer();
            }

            if (pendingUrl.isEmpty()) {
                releasePlayer();
                return;
            }

            if (surfaceReady && mediaPlayer == null && retryRunnable == null) {
                startPlayback();
            }
        });
    }

    public boolean hasVideoFrame() {
        return hasVideoFrame;
    }

    public void stop() {
        mainHandler.post(() -> {
            pendingUrl = "";
            hasVideoFrame = false;
            generation++;
            cancelRetry();
            releasePlayer();
        });
    }

    public void release() {
        releaseRequested = true;
        mainHandler.post(() -> {
            if (released) {
                return;
            }

            released = true;
            pendingUrl = "";
            hasVideoFrame = false;
            generation++;
            cancelRetry();
            releasePlayer();
            getHolder().removeCallback(this);
        });
    }

    @Override
    public void surfaceCreated(SurfaceHolder holder) {
        surfaceReady = true;
        if (!released && !releaseRequested && !pendingUrl.isEmpty()) {
            startPlayback();
        }
    }

    @Override
    public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) {
        // SurfaceView scales the decoder's native-size buffer to its layout.
    }

    @Override
    public void surfaceDestroyed(SurfaceHolder holder) {
        surfaceReady = false;
        hasVideoFrame = false;
        generation++;
        cancelRetry();
        releasePlayer();
    }

    private void startPlayback() {
        if (released || releaseRequested || !surfaceReady || pendingUrl.isEmpty() || mediaPlayer != null) {
            return;
        }

        final String url = pendingUrl;
        final int playerGeneration = ++generation;
        hasVideoFrame = false;
        final MediaPlayer player = new MediaPlayer();
        mediaPlayer = player;

        try {
            player.setAudioAttributes(new AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_MEDIA)
                    .setContentType(AudioAttributes.CONTENT_TYPE_MOVIE)
                    .build());
            player.setVolume(0f, 0f);
            player.setScreenOnWhilePlaying(false);
            player.setDisplay(getHolder());
            player.setOnPreparedListener(preparedPlayer -> {
                if (!isCurrent(preparedPlayer, playerGeneration)) {
                    return;
                }

                try {
                    preparedPlayer.start();
                    scheduleStablePlaybackReset(preparedPlayer, playerGeneration);
                } catch (IllegalStateException error) {
                    handlePlaybackFailure(preparedPlayer, playerGeneration, "start failed", error);
                }
            });
            player.setOnErrorListener((failedPlayer, what, extra) -> {
                handlePlaybackFailure(failedPlayer, playerGeneration,
                        "MediaPlayer error " + what + ", " + extra, null);
                return true;
            });
            player.setOnInfoListener((infoPlayer, what, extra) -> {
                if (isCurrent(infoPlayer, playerGeneration) &&
                        what == MediaPlayer.MEDIA_INFO_VIDEO_RENDERING_START) {
                    hasVideoFrame = true;
                }
                return false;
            });
            player.setOnCompletionListener(completedPlayer ->
                    handlePlaybackFailure(completedPlayer, playerGeneration, "stream ended", null));
            player.setDataSource(getContext().getApplicationContext(), Uri.parse(url));
            player.prepareAsync();
        } catch (IOException | IllegalArgumentException | IllegalStateException | SecurityException error) {
            handlePlaybackFailure(player, playerGeneration, "RTSP open failed", error);
        }
    }

    private boolean isCurrent(MediaPlayer player, int playerGeneration) {
        return !released && !releaseRequested && mediaPlayer == player && generation == playerGeneration;
    }

    private void handlePlaybackFailure(MediaPlayer player, int playerGeneration, String message, Exception error) {
        if (!isCurrent(player, playerGeneration)) {
            return;
        }

        if (error == null) {
            android.util.Log.w(TAG, message + " | " + pendingUrl);
        } else {
            android.util.Log.w(TAG, message + " | " + pendingUrl, error);
        }

        releasePlayer();
        scheduleRetry();
    }

    private void scheduleRetry() {
        if (released || releaseRequested || !surfaceReady || pendingUrl.isEmpty() || retryRunnable != null) {
            return;
        }

        int shift = Math.min(retryCount, 4);
        long jitterMs = (pendingUrl.hashCode() & 0x7fffffff) % 120;
        long delay = Math.min(MAX_RETRY_DELAY_MS, (FIRST_RETRY_DELAY_MS << shift) + jitterMs);
        retryCount++;
        retryRunnable = () -> {
            retryRunnable = null;
            if (!released && !releaseRequested && surfaceReady && !pendingUrl.isEmpty()) {
                startPlayback();
            }
        };
        mainHandler.postDelayed(retryRunnable, delay);
    }

    private void scheduleStablePlaybackReset(MediaPlayer player, int playerGeneration) {
        cancelStablePlaybackReset();
        stablePlaybackRunnable = () -> {
            if (isCurrent(player, playerGeneration)) {
                retryCount = 0;
            }
            stablePlaybackRunnable = null;
        };
        mainHandler.postDelayed(stablePlaybackRunnable, STABLE_PLAYBACK_RESET_MS);
    }

    private void cancelRetry() {
        if (retryRunnable != null) {
            mainHandler.removeCallbacks(retryRunnable);
            retryRunnable = null;
        }
    }

    private void cancelStablePlaybackReset() {
        if (stablePlaybackRunnable != null) {
            mainHandler.removeCallbacks(stablePlaybackRunnable);
            stablePlaybackRunnable = null;
        }
    }

    private void releasePlayer() {
        cancelStablePlaybackReset();
        hasVideoFrame = false;
        MediaPlayer player = mediaPlayer;
        mediaPlayer = null;
        if (player == null) {
            return;
        }

        player.setOnPreparedListener(null);
        player.setOnErrorListener(null);
        player.setOnCompletionListener(null);
        player.setOnInfoListener(null);
        try {
            player.release();
        } catch (RuntimeException error) {
            android.util.Log.d(TAG, "MediaPlayer release completed during shutdown", error);
        }
    }
}
