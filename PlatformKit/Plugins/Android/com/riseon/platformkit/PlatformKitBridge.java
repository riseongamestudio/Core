package com.riseon.platformkit;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.DialogInterface;
import android.view.HapticFeedbackConstants;
import android.view.SoundEffectConstants;
import android.view.View;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.graphics.Color;
import android.content.res.Configuration;
import android.provider.Settings;
import android.util.Log;
import com.unity3d.player.UnityPlayer;

public final class PlatformKitBridge {
  // Touched on the UI thread only.
  private static final java.util.HashMap<Integer, AlertDialog> alerts = new java.util.HashMap<>();
  private PlatformKitBridge() {}
  public static void dismissAlert(final Activity activity, final int requestId) {
    if (activity == null) return;
    activity.runOnUiThread(() -> { AlertDialog dialog = alerts.remove(requestId); if (dialog != null) dialog.dismiss(); });
  }
  public static void showAlert(final Activity activity, final String title, final String message, final String[] labels, final int[] styles, final int[] enabled, final boolean list, final int requestId) {
    if (activity == null) { UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":-1"); return; }
    activity.runOnUiThread(() -> {
      if (activity.isFinishing() || activity.isDestroyed()) { UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":-1"); return; }
      int theme = isDarkTheme(activity) ? android.R.style.Theme_DeviceDefault_Dialog_Alert : android.R.style.Theme_DeviceDefault_Light_Dialog_Alert;
      AlertDialog.Builder builder = new AlertDialog.Builder(activity, theme)
          .setTitle(title).setMessage(message).setCancelable(false).setOnCancelListener(null);
      if (list) { showList(activity, builder, message, labels, styles, enabled, requestId); return; }
      boolean positiveUsed = false, negativeUsed = false, neutralUsed = false;
      int[] roles = new int[labels.length];
      java.util.ArrayList<Integer> destructiveButtons = new java.util.ArrayList<>();
      for (int i = 0; i < labels.length && i < 3; i++) {
        final int index = i;
        DialogInterface.OnClickListener listener = (d, w) -> { alerts.remove(requestId); UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":" + index); };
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
        roles[i] = role;
        if (style == 2) destructiveButtons.add(role);
      }
      AlertDialog dialog = builder.show();
      alerts.put(requestId, dialog);
      dialog.setCanceledOnTouchOutside(false);
      for (int i = 0; i < roles.length; i++) dialog.getButton(roles[i]).setEnabled(enabled[i] == 1);
      for (int role : destructiveButtons) dialog.getButton(role).setTextColor(Color.rgb(190, 20, 20));
    });
  }
  // The system places at most three buttons side by side, so a longer choice goes one under another. The cancel action keeps its usual place.
  private static void showList(Activity activity, AlertDialog.Builder builder, String message, String[] labels, int[] styles, int[] enabled, int requestId) {
    LinearLayout body = new LinearLayout(builder.getContext());
    body.setOrientation(LinearLayout.VERTICAL);
    int side = Math.round(24 * activity.getResources().getDisplayMetrics().density);
    body.setPadding(side, side / 3, side, 0);
    TextView text = new TextView(builder.getContext());
    text.setText(message);
    text.setTextAppearance(android.R.style.TextAppearance_DeviceDefault_Small);
    body.addView(text);
    ScrollView scroll = new ScrollView(builder.getContext());
    scroll.addView(body);
    builder.setMessage(null).setView(scroll);
    AlertDialog[] dialog = new AlertDialog[1];
    int cancel = -1;
    for (int i = 0; i < labels.length; i++) {
      final int index = i;
      if (styles[i] == 1) {
        cancel = i;
        builder.setNegativeButton(labels[i], (d, w) -> { alerts.remove(requestId); UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":" + index); });
        continue;
      }
      Button button = new Button(builder.getContext());
      button.setAllCaps(false);
      button.setText(labels[i]);
      button.setEnabled(enabled[i] == 1);
      if (styles[i] == 2) button.setTextColor(Color.rgb(190, 20, 20));
      // A second tap can arrive before the dialog is gone.
      button.setOnClickListener(view -> {
        if (alerts.remove(requestId) == null) return;
        dialog[0].dismiss();
        UnityPlayer.UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", requestId + ":" + index);
      });
      body.addView(button);
    }
    dialog[0] = builder.show();
    dialog[0].setCanceledOnTouchOutside(false);
    alerts.put(requestId, dialog[0]);
    if (cancel >= 0) dialog[0].getButton(DialogInterface.BUTTON_NEGATIVE).setEnabled(enabled[cancel] == 1);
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