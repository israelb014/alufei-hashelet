package com.ibfix.alufeihashelet;

import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.media.AudioManager;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.speech.tts.TextToSpeech;
import android.view.InputDevice;
import android.view.KeyEvent;
import android.view.MotionEvent;
import com.unity3d.player.UnityPlayer;
import com.unity3d.player.UnityPlayerGameActivity;
import java.util.Locale;

/**
 * The game activity. Besides sending Back to the game it records the raw controller state exactly as Android
 * reports it (every axis and key), so the game can read the DualSense whatever layout the Input System picked,
 * speaks Hebrew with the built-in text to speech, opens system settings and hands a downloaded update to the installer.
 */
public class GameMain extends UnityPlayerGameActivity {
    static GameMain self;

    // ---------------------------------------------------------------- raw controller state
    static final int AXES = 48;
    static final int KEYS = 320;
    static final float[] axes = new float[AXES];
    static final boolean[] axisSeen = new boolean[AXES];
    static final boolean[] keys = new boolean[KEYS];
    static volatile boolean motionSeen;
    static volatile int lastKey = -1;
    static volatile String deviceName = "";

    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        self = this;
        // The volume keys change the media volume at all times, also on a menu with nothing playing
        setVolumeControlStream(AudioManager.STREAM_MUSIC);
        initSpeech(null);
    }

    static boolean fromController(int source) {
        return (source & InputDevice.SOURCE_GAMEPAD) == InputDevice.SOURCE_GAMEPAD
            || (source & InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK
            || (source & InputDevice.SOURCE_DPAD) == InputDevice.SOURCE_DPAD;
    }

    @Override
    public boolean dispatchGenericMotionEvent(MotionEvent e) {
        if ((e.getSource() & InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK && e.getAction() == MotionEvent.ACTION_MOVE) {
            InputDevice d = e.getDevice();
            if (d != null) {
                for (InputDevice.MotionRange r : d.getMotionRanges()) {
                    int a = r.getAxis();
                    if (a >= 0 && a < AXES && (r.getSource() & InputDevice.SOURCE_JOYSTICK) != 0) {
                        axes[a] = e.getAxisValue(a);
                        axisSeen[a] = true;
                    }
                }
                deviceName = d.getName();
            }
            motionSeen = true;
        }
        return super.dispatchGenericMotionEvent(e);
    }

    @Override
    public boolean dispatchKeyEvent(KeyEvent event) {
        int code = event.getKeyCode();
        boolean pad = fromController(event.getSource());
        if (pad && code >= 0 && code < KEYS && code != KeyEvent.KEYCODE_BACK) {
            if (event.getAction() == KeyEvent.ACTION_DOWN) { keys[code] = true; lastKey = code; }
            else if (event.getAction() == KeyEvent.ACTION_UP) keys[code] = false;
            if (event.getDevice() != null) deviceName = event.getDevice().getName();
        }
        if (code == KeyEvent.KEYCODE_BACK) {
            // A controller's circle button can arrive as Back when nothing claims it: the game reads circle itself
            if (!pad && event.getAction() == KeyEvent.ACTION_UP && !event.isCanceled()) sendBack();
            return true;
        }
        return super.dispatchKeyEvent(event);
    }

    @Override
    public void onBackPressed() {
        sendBack();
    }

    private void sendBack() {
        UnityPlayer.UnitySendMessage("App", "OnSystemBack", "");
    }

    /** Axes 0..47 as Android reports them, then 1/0 for every key code 0..319. One call per frame. */
    public static float[] rawState() {
        float[] r = new float[AXES + KEYS + 1];
        for (int i = 0; i < AXES; i++) r[i] = axisSeen[i] ? axes[i] : Float.NaN;
        for (int i = 0; i < KEYS; i++) r[AXES + i] = keys[i] ? 1f : 0f;
        r[AXES + KEYS] = motionSeen ? 1f : 0f;
        return r;
    }

    public static int lastKeyCode() { return lastKey; }

    /** For the self-test on an emulator: adb shell am start -n ... --ez selftest true */
    public static boolean intentFlag(String key) {
        return self != null && self.getIntent() != null && self.getIntent().getBooleanExtra(key, false);
    }
    public static String rawDeviceName() { return deviceName; }

    /** Names of connected controllers, empty when none: a gamepad that sends no input yet still counts. */
    public static String controllers() {
        StringBuilder b = new StringBuilder();
        for (int id : InputDevice.getDeviceIds()) {
            InputDevice d = InputDevice.getDevice(id);
            if (d == null || d.isVirtual()) continue;
            int s = d.getSources();
            if ((s & InputDevice.SOURCE_GAMEPAD) == InputDevice.SOURCE_GAMEPAD || (s & InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK) {
                if (b.length() > 0) b.append('|');
                b.append(d.getName());
            }
        }
        if (b.length() == 0) {
            // Nothing connected any more: drop whatever was held, so a lost controller does not keep a stick pushed
            for (int i = 0; i < AXES; i++) { axes[i] = 0; }
            for (int i = 0; i < KEYS; i++) keys[i] = false;
        }
        return b.toString();
    }

    // ---------------------------------------------------------------- speech
    static TextToSpeech tts;
    static volatile int speechState;   // 0 starting, 1 ready with Hebrew, 2 no Hebrew
    static boolean triedGoogle;

    static void initSpeech(final String engine) {
        try {
            TextToSpeech.OnInitListener l = new TextToSpeech.OnInitListener() {
                @Override public void onInit(int status) {
                    boolean ok = false;
                    if (status == TextToSpeech.SUCCESS && tts != null) {
                        int r = tts.setLanguage(new Locale("he", "IL"));
                        ok = r != TextToSpeech.LANG_MISSING_DATA && r != TextToSpeech.LANG_NOT_SUPPORTED;
                        if (ok) { tts.setSpeechRate(0.92f); tts.setPitch(1.08f); }
                    }
                    if (!ok && !triedGoogle) {
                        // Samsung's own engine has no Hebrew; Google's speech engine does and is on almost every phone
                        triedGoogle = true;
                        if (tts != null) tts.shutdown();
                        initSpeech("com.google.android.tts");
                        return;
                    }
                    speechState = ok ? 1 : 2;
                }
            };
            tts = engine == null ? new TextToSpeech(self, l) : new TextToSpeech(self, l, engine);
        } catch (Exception e) {
            speechState = 2;
        }
    }

    public static int speechState() { return speechState; }

    public static void speak(String text) {
        if (tts == null || speechState != 1) return;
        tts.speak(text, TextToSpeech.QUEUE_FLUSH, null, "line");
    }

    /** For checking pronunciation: writes one voice line to a WAV file. */
    public static boolean synth(String text, String path) {
        if (tts == null || speechState != 1) return false;
        java.io.File f = new java.io.File(path);
        f.getParentFile().mkdirs();
        return tts.synthesizeToFile(text, null, f, "s" + text.hashCode()) == TextToSpeech.SUCCESS;
    }

    public static void stopSpeaking() { if (tts != null) tts.stop(); }

    public static boolean speaking() { return tts != null && tts.isSpeaking(); }

    // ---------------------------------------------------------------- settings and updates
    public static void openBluetoothSettings() {
        try {
            Intent i = new Intent(Settings.ACTION_BLUETOOTH_SETTINGS);
            i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            self.startActivity(i);
        } catch (Exception e) {
            Intent i = new Intent(Settings.ACTION_SETTINGS);
            i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            self.startActivity(i);
        }
    }

    public static boolean canInstall() {
        return self.getPackageManager().canRequestPackageInstalls();
    }

    public static void openInstallPermission() {
        Intent i = new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + self.getPackageName()));
        i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        self.startActivity(i);
    }

    /** name is a file in the cache folder, served to the installer by ApkProvider. */
    public static void install(String name) {
        Uri uri = Uri.parse("content://" + self.getPackageName() + ".apk/" + name);
        Intent i = new Intent(Intent.ACTION_VIEW);
        i.setDataAndType(uri, "application/vnd.android.package-archive");
        i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
        self.startActivity(i);
    }
}
