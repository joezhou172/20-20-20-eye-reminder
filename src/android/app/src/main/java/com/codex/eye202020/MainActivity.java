package com.codex.eye202020;

import android.Manifest;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

public final class MainActivity extends Activity {
    static final String ACTION_START_REST = "com.codex.eye202020.START_REST";

    private static final int BG = Color.rgb(244, 248, 246);
    private static final int SURFACE = Color.WHITE;
    private static final int INK = Color.rgb(28, 38, 44);
    private static final int MUTED = Color.rgb(88, 101, 108);
    private static final int PRIMARY = Color.rgb(31, 126, 116);
    private static final int PRIMARY_DARK = Color.rgb(22, 88, 82);
    private static final int SOFT = Color.rgb(228, 240, 236);

    private final Handler handler = new Handler(Looper.getMainLooper());
    private EditText intervalInput;
    private EditText restInput;
    private TextView statusText;
    private TextView serviceText;
    private TextView countdownText;
    private Runnable countdownTask;
    private Runnable statusTask;
    private long restEndsAt;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        configureWindow();
        NotificationHelper.createChannels(this);
        requestNotificationPermission();
        buildUi();
        ReminderScheduler.ensureScheduled(this);
        ReminderService.ensureRunning(this);
        handleIntent(getIntent());
    }

    @Override
    protected void onResume() {
        super.onResume();
        refreshStatus();
        startStatusLoop();
    }

    @Override
    protected void onPause() {
        if (statusTask != null) {
            handler.removeCallbacks(statusTask);
        }
        super.onPause();
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        handleIntent(intent);
    }

    private void buildUi() {
        boolean compact = screenWidthDp() < 380;
        int outerPad = compact ? dp(14) : dp(22);
        int cardPad = compact ? dp(16) : dp(20);

        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.setBackgroundColor(BG);

        LinearLayout viewport = new LinearLayout(this);
        viewport.setOrientation(LinearLayout.VERTICAL);
        viewport.setGravity(Gravity.CENTER_HORIZONTAL);
        viewport.setPadding(outerPad, outerPad, outerPad, outerPad);
        scroll.addView(viewport, new ScrollView.LayoutParams(
            ScrollView.LayoutParams.MATCH_PARENT,
            ScrollView.LayoutParams.WRAP_CONTENT));
        setContentView(scroll);

        LinearLayout content = new LinearLayout(this);
        content.setOrientation(LinearLayout.VERTICAL);
        int contentWidth = screenWidthDp() >= 600 ? dp(540) : ViewGroup.LayoutParams.MATCH_PARENT;
        viewport.addView(content, new LinearLayout.LayoutParams(contentWidth, LinearLayout.LayoutParams.WRAP_CONTENT));

        LinearLayout hero = panel(cardPad);
        LinearLayout heroRow = row(Gravity.CENTER_VERTICAL);
        EyeLogoView logo = new EyeLogoView(this);
        heroRow.addView(logo, new LinearLayout.LayoutParams(dp(58), dp(58)));

        LinearLayout titleBlock = new LinearLayout(this);
        titleBlock.setOrientation(LinearLayout.VERTICAL);
        titleBlock.setPadding(dp(14), 0, 0, 0);
        heroRow.addView(titleBlock, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1));

        TextView title = text("20-20-20 护眼提醒", compact ? 22 : 24, true, INK);
        titleBlock.addView(title, matchWrap());
        TextView desc = text("安静后台计时，到点只通知；你确认后才开始休息。", 14, false, MUTED);
        desc.setPadding(0, dp(4), 0, 0);
        titleBlock.addView(desc, matchWrap());
        hero.addView(heroRow, matchWrap());
        content.addView(hero, spaced());

        LinearLayout stateCard = panel(cardPad);
        TextView stateLabel = text("当前状态", 13, true, PRIMARY_DARK);
        stateCard.addView(stateLabel, matchWrap());
        statusText = text("已启动", 18, true, INK);
        statusText.setPadding(0, dp(8), 0, 0);
        stateCard.addView(statusText, matchWrap());
        serviceText = text("", 13, false, MUTED);
        serviceText.setPadding(0, dp(6), 0, 0);
        stateCard.addView(serviceText, matchWrap());
        countdownText = text("", compact ? 42 : 48, true, PRIMARY);
        countdownText.setGravity(Gravity.CENTER);
        countdownText.setSingleLine(true);
        countdownText.setIncludeFontPadding(true);
        countdownText.setMinHeight(dp(compact ? 96 : 110));
        countdownText.setPadding(0, dp(10), 0, dp(10));
        stateCard.addView(countdownText, countdownParams(compact));
        content.addView(stateCard, spaced());

        LinearLayout settingsCard = panel(cardPad);
        settingsCard.addView(text("时间设置", 13, true, PRIMARY_DARK), matchWrap());
        settingsCard.addView(label("提醒间隔（分钟）"));
        intervalInput = numberInput(Settings.intervalMinutes(this));
        settingsCard.addView(intervalInput, matchWrap());
        settingsCard.addView(label("休息时长（秒）"));
        restInput = numberInput(Settings.restSeconds(this));
        settingsCard.addView(restInput, matchWrap());
        settingsCard.addView(button("保存时间设置", true, v -> saveSettings()), buttonParams());
        content.addView(settingsCard, spaced());

        LinearLayout actionsCard = panel(cardPad);
        actionsCard.addView(text("操作", 13, true, PRIMARY_DARK), matchWrap());
        actionsCard.addView(button("立即提醒", true, v -> showLocalReminder()), buttonParams());
        actionsCard.addView(button("开始休息", false, v -> startRest()), buttonParams());
        actionsCard.addView(button("测试提示音", false, v -> CanonSound.playNeedRest()), buttonParams());
        actionsCard.addView(button("后台运行权限", false, v -> openBatterySettings()), buttonParams());
        content.addView(actionsCard, spaced());
    }

    private void handleIntent(Intent intent) {
        if (intent != null && ACTION_START_REST.equals(intent.getAction())) {
            startRest();
        }
    }

    private void saveSettings() {
        int interval = parseInt(intervalInput, 20);
        int rest = parseInt(restInput, 20);
        Settings.saveTiming(this, interval, rest);
        intervalInput.setText(String.valueOf(Settings.intervalMinutes(this)));
        restInput.setText(String.valueOf(Settings.restSeconds(this)));
        ReminderScheduler.scheduleNext(this);
        statusText.setText("已保存，下一次提醒已重新安排。");
        refreshStatus();
    }

    private void showLocalReminder() {
        ReminderService.showDueReminder(this);
        statusText.setText("已发送提醒；点击通知中的“开始休息”才会倒计时。");
        refreshStatus();
    }

    private void startRest() {
        if (countdownTask != null) {
            handler.removeCallbacks(countdownTask);
        }

        int seconds = Settings.restSeconds(this);
        ReminderService.markRestStarted(this, seconds);
        restEndsAt = System.currentTimeMillis() + seconds * 1000L;
        statusText.setText("正在休息，看向约 6 米外");

        countdownTask = new Runnable() {
            @Override
            public void run() {
                long remaining = Math.max(0, (restEndsAt - System.currentTimeMillis() + 999) / 1000);
                countdownText.setText(String.format("%02d:%02d", remaining / 60, remaining % 60));
                if (remaining <= 0) {
                    CanonSound.playFinished();
                    countdownText.setText("");
                    statusText.setText("休息完成，已安排下一次提醒。");
                    ReminderService.scheduleNext(MainActivity.this);
                    refreshStatus();
                } else {
                    handler.postDelayed(countdownTask, 250);
                }
            }
        };
        countdownTask.run();
    }

    private void refreshStatus() {
        if (serviceText == null || countdownText == null) {
            return;
        }

        long now = System.currentTimeMillis();
        long restingUntil = Settings.restingUntil(this);
        if (restingUntil > now) {
            serviceText.setText("后台服务运行中；休息计时由当前界面显示。");
            return;
        }

        if (Settings.isWaitingForRest(this)) {
            serviceText.setText("已提醒，正在等待你确认开始休息。");
            return;
        }

        long nextAt = Settings.nextReminderAt(this);
        if (nextAt > now) {
            long minutes = Math.max(1, (nextAt - now + 59_999L) / 60_000L);
            serviceText.setText("后台服务运行中；约 " + minutes + " 分钟后提醒。");
        } else {
            serviceText.setText("后台服务运行中；正在等待下一次调度。");
        }
    }

    private void startStatusLoop() {
        if (statusTask != null) {
            handler.removeCallbacks(statusTask);
        }
        statusTask = new Runnable() {
            @Override
            public void run() {
                refreshStatus();
                handler.postDelayed(this, 15_000L);
            }
        };
        statusTask.run();
    }

    private void openBatterySettings() {
        try {
            if (Build.VERSION.SDK_INT >= 23) {
                PowerManager powerManager = (PowerManager) getSystemService(POWER_SERVICE);
                if (powerManager != null && !powerManager.isIgnoringBatteryOptimizations(getPackageName())) {
                    Intent request = new Intent(android.provider.Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS);
                    request.setData(Uri.parse("package:" + getPackageName()));
                    startActivity(request);
                    return;
                }
            }

            startActivity(new Intent(android.provider.Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS));
        } catch (Exception ignored) {
            startActivity(new Intent(android.provider.Settings.ACTION_APPLICATION_DETAILS_SETTINGS)
                .setData(Uri.parse("package:" + getPackageName())));
        }
    }

    private void requestNotificationPermission() {
        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[] { Manifest.permission.POST_NOTIFICATIONS }, 202020);
        }
    }

    private void configureWindow() {
        Window window = getWindow();
        window.setStatusBarColor(BG);
        window.setNavigationBarColor(BG);
        if (Build.VERSION.SDK_INT >= 23) {
            window.getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        }
    }

    private LinearLayout panel(int padding) {
        LinearLayout layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        layout.setPadding(padding, padding, padding, padding);
        layout.setBackground(round(SURFACE, dp(18)));
        if (Build.VERSION.SDK_INT >= 21) {
            layout.setElevation(dp(2));
        }
        return layout;
    }

    private LinearLayout row(int gravity) {
        LinearLayout layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.HORIZONTAL);
        layout.setGravity(gravity);
        return layout;
    }

    private TextView label(String text) {
        TextView view = text(text, 13, true, MUTED);
        view.setPadding(0, dp(14), 0, dp(5));
        return view;
    }

    private TextView text(String text, int sp, boolean bold, int color) {
        TextView view = new TextView(this);
        view.setText(text);
        view.setTextSize(sp);
        view.setTextColor(color);
        view.setIncludeFontPadding(true);
        if (bold) {
            view.setTypeface(Typeface.DEFAULT_BOLD);
        }
        return view;
    }

    private EditText numberInput(int value) {
        EditText editText = new EditText(this);
        editText.setInputType(InputType.TYPE_CLASS_NUMBER);
        editText.setText(String.valueOf(value));
        editText.setTextSize(18);
        editText.setSingleLine(true);
        editText.setPadding(dp(14), 0, dp(14), 0);
        editText.setMinHeight(dp(48));
        editText.setTextColor(INK);
        editText.setBackground(round(Color.rgb(246, 249, 248), dp(12), Color.rgb(209, 224, 220), 1));
        return editText;
    }

    private Button button(String text, boolean primary, View.OnClickListener listener) {
        Button button = new Button(this);
        button.setText(text);
        button.setTextSize(15);
        button.setAllCaps(false);
        button.setMinHeight(dp(48));
        button.setTextColor(primary ? Color.WHITE : PRIMARY_DARK);
        button.setBackground(round(primary ? PRIMARY : SOFT, dp(14)));
        button.setOnClickListener(listener);
        return button;
    }

    private LinearLayout.LayoutParams matchWrap() {
        return new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT);
    }

    private LinearLayout.LayoutParams spaced() {
        LinearLayout.LayoutParams params = matchWrap();
        params.setMargins(0, 0, 0, dp(14));
        return params;
    }

    private LinearLayout.LayoutParams buttonParams() {
        LinearLayout.LayoutParams params = matchWrap();
        params.setMargins(0, dp(10), 0, 0);
        return params;
    }

    private LinearLayout.LayoutParams countdownParams(boolean compact) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            dp(compact ? 104 : 118));
        params.setMargins(0, dp(8), 0, dp(2));
        return params;
    }

    private GradientDrawable round(int color, int radius) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setColor(color);
        drawable.setCornerRadius(radius);
        return drawable;
    }

    private GradientDrawable round(int color, int radius, int strokeColor, int strokeDp) {
        GradientDrawable drawable = round(color, radius);
        drawable.setStroke(dp(strokeDp), strokeColor);
        return drawable;
    }

    private int parseInt(EditText input, int fallback) {
        try {
            return Integer.parseInt(input.getText().toString().trim());
        } catch (Exception ignored) {
            return fallback;
        }
    }

    private int screenWidthDp() {
        return (int) (getResources().getDisplayMetrics().widthPixels / getResources().getDisplayMetrics().density);
    }

    private int dp(int value) {
        return (int) (value * getResources().getDisplayMetrics().density + 0.5f);
    }

    private static final class EyeLogoView extends View {
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final RectF rect = new RectF();

        EyeLogoView(Activity activity) {
            super(activity);
        }

        @Override
        protected void onDraw(Canvas canvas) {
            super.onDraw(canvas);
            float size = Math.min(getWidth(), getHeight());
            float left = (getWidth() - size) / 2f;
            float top = (getHeight() - size) / 2f;
            rect.set(left + 1, top + 1, left + size - 1, top + size - 1);

            paint.setStyle(Paint.Style.FILL);
            paint.setColor(PRIMARY);
            canvas.drawOval(rect, paint);

            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(size / 14f);
            paint.setStrokeCap(Paint.Cap.ROUND);
            paint.setColor(Color.rgb(232, 250, 242));
            Path horizon = new Path();
            horizon.moveTo(left + size * 0.22f, top + size * 0.66f);
            horizon.cubicTo(left + size * 0.40f, top + size * 0.56f, left + size * 0.58f, top + size * 0.76f, left + size * 0.78f, top + size * 0.62f);
            canvas.drawPath(horizon, paint);

            paint.setStyle(Paint.Style.FILL);
            paint.setTextAlign(Paint.Align.CENTER);
            paint.setTypeface(Typeface.DEFAULT_BOLD);
            paint.setTextSize(size * 0.40f);
            paint.setColor(Color.WHITE);
            canvas.drawText("20", left + size / 2f, top + size * 0.47f, paint);
        }
    }
}
