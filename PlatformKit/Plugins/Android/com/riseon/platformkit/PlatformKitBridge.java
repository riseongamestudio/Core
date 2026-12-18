package com.riseon.platformkit;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.DialogInterface;
import android.view.HapticFeedbackConstants;
import android.view.SoundEffectConstants;
import android.view.View;
import android.graphics.Color;
import android.content.res.Configuration;
import android.provider.Settings;
import android.util.Log;
import com.unity3d.player.UnityPlayer;

public final class PlatformKitBridge {
  private PlatformKitBridge() {}
  public static void showAlert(final Activity activity, final String title, final String message, final String[] labels, final int[] styles, final int requestId) {
    if (activity == null) { UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":-1"); return; }
    activity.runOnUiThread(() -> {
      int theme = isDarkTheme(activity) ? android.R.style.Theme_DeviceDefault_Dialog_Alert : android.R.style.Theme_DeviceDefault_Light_Dialog_Alert;
      AlertDialog.Builder builder = new AlertDialog.Builder(activity, theme)
          .setTitle(title).setMessage(message).setCancelable(false).setOnCancelListener(null);
      boolean positiveUsed = false, negativeUsed = false, neutralUsed = false;
      java.util.ArrayList<Integer> destructiveButtons = new java.util.ArrayList<>();
      for (int i = 0; i < labels.length && i < 3; i++) {
        final int index = i;
        DialogInterface.OnClickListener listener = (d, w) -> UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":" + index);
        int style = styles != null && i < styles.length ? styles[i] : 0;
        int role;
        if (style == 1 && !negativeUsed) { role = DialogInterface.BUTTON_NEGATIVE; negativeUsed = true; }
        else if (style == 2 && !neutralUsed) { role = DialogInterface.BUTTON_NEUTRAL; neutralUsed = true; }
        else if (!positiveUsed) { role = DialogInterface.BUTTON_POSITIVE; positiveUsed = true; }
        else if (!neutralUsed) { role = DialogInterface.BUTTON_NEUTRAL; neutralUsed = true; }
        else { role = DialogInterface.BUTTON_NEGATIVE; negativeUsed = true; }
        if (role == DialogInterface.BUTTON_POSITIVE) builder.setPositiveButton(labels[i], listener);
        else if (role == DialogInterface.BUTTON_NEGATIVE) builder.setNegativeButton(labels[i], listener);
        else builder.setNeutralButton(labels[i], listener);
        if (style == 2) destructiveButtons.add(role);
      }
      AlertDialog dialog = builder.show();
      dialog.setCanceledOnTouchOutside(false);
      for (int role : destructiveButtons) dialog.getButton(role).setTextColor(Color.rgb(190, 20, 20));
    });
  }
  public static boolean isDarkTheme(Activity activity) {
    return (activity.getResources().getConfiguration().uiMode & Configuration.UI_MODE_NIGHT_MASK) == Configuration.UI_MODE_NIGHT_YES;
  }
  public static boolean isReducedMotion(Activity activity) {
    return Settings.Global.getFloat(activity.getContentResolver(), Settings.Global.ANIMATOR_DURATION_SCALE, 1f) == 0f;
  }
  public static void feedback(Activity activity, int cue) {
    if (activity == null) return;
    activity.runOnUiThread(() -> {
      View view = activity.getWindow().getDecorView();
      boolean accepted = false;
      if (cue == 1 || cue == 2) accepted = view.performHapticFeedback(cue == 1 ? HapticFeedbackConstants.CONFIRM : HapticFeedbackConstants.REJECT);
      else if (cue == 3) accepted = view.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS);
      else if (cue == 4) accepted = view.performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK);
      else view.playSoundEffect(SoundEffectConstants.CLICK);
      Log.v("PlatformKit", "feedback cue=" + cue + " accepted=" + accepted + " hapticEnabled=" + view.isHapticFeedbackEnabled() + " soundEnabled=" + view.isSoundEffectsEnabled());
    });
  }
}
