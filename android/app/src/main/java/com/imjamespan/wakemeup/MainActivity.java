package com.imjamespan.wakemeup;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.SharedPreferences;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.os.Bundle;
import android.text.InputType;
import android.view.View;
import android.widget.*;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.net.*;
import java.util.ArrayList;
import java.util.List;

public final class MainActivity extends Activity {
    private static final int LIMIT = 10;
    private static final int BLUE = Color.rgb(36, 90, 219);
    private final List<Device> devices = new ArrayList<>();
    private SharedPreferences preferences;
    private LinearLayout page;
    private TextView status;
    private boolean chinese;
    private boolean storageReady = true;
    private boolean sending;

    private record Device(String name, String mac, String host, String mask, int port, boolean lan) {}

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        preferences = getSharedPreferences("devices", MODE_PRIVATE);
        chinese = state != null && state.getBoolean("chinese");
        try {
            JSONArray saved = new JSONArray(preferences.getString("list", "[]"));
            for (int i = 0; i < Math.min(LIMIT, saved.length()); i++) {
                JSONObject item = saved.getJSONObject(i);
                devices.add(new Device(item.getString("name"), item.getString("mac"),
                    item.getString("host"), item.getString("mask"), item.getInt("port"), item.getBoolean("lan")));
            }
        } catch (JSONException error) {
            devices.clear();
            storageReady = false;
        }
        render();
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        state.putBoolean("chinese", chinese);
        super.onSaveInstanceState(state);
    }

    private String tr(String english, String chineseText) {
        return chinese ? chineseText : english;
    }

    private int dp(int value) {
        return Math.round(value * getResources().getDisplayMetrics().density);
    }

    private LinearLayout column(int padding) {
        LinearLayout layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        layout.setPadding(dp(padding), dp(padding), dp(padding), dp(padding));
        return layout;
    }

    private TextView label(LinearLayout parent, String value, int size) {
        TextView view = new TextView(this);
        view.setText(value);
        view.setTextSize(size);
        view.setPadding(0, dp(6), 0, dp(6));
        parent.addView(view);
        return view;
    }

    private Button button(LinearLayout parent, String title, boolean primary, View.OnClickListener action) {
        Button button = new Button(this);
        button.setAllCaps(false);
        button.setText(title);
        if (primary) {
            button.setBackgroundTintList(ColorStateList.valueOf(BLUE));
            button.setTextColor(Color.WHITE);
        }
        button.setOnClickListener(action);
        parent.addView(button);
        return button;
    }

    private void render() {
        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        page = column(20);
        page.setBackgroundColor(Color.rgb(241, 245, 249));
        scroll.addView(page);
        scroll.setOnApplyWindowInsetsListener((view, insets) -> {
            view.setPadding(insets.getSystemWindowInsetLeft(), insets.getSystemWindowInsetTop(),
                insets.getSystemWindowInsetRight(), insets.getSystemWindowInsetBottom());
            return insets;
        });
        setContentView(scroll);

        LinearLayout header = new LinearLayout(this);
        page.addView(header);
        TextView heading = label(header, "WakeMeUp", 27);
        heading.setLayoutParams(new LinearLayout.LayoutParams(0, -2, 1));
        button(header, tr("简体中文", "English"), false, view -> {
            chinese = !chinese;
            render();
        }).setEnabled(!sending);
        label(page, tr("Saved computers", "已保存的电脑") + "  " + devices.size() + "/" + LIMIT, 16);
        button(page, tr("Add computer", "新增电脑"), true, view -> edit(-1))
            .setEnabled(storageReady && !sending && devices.size() < LIMIT);
        if (!storageReady) {
            label(page, tr("Saved computers could not be loaded.", "无法读取已保存的电脑。"), 15);
        } else if (devices.isEmpty()) {
            label(page, tr("No computers saved yet.", "还没有保存电脑。"), 15);
        }
        status = label(page, "", 15);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);

        for (int i = 0; i < devices.size(); i++) {
            int index = i;
            Device device = devices.get(i);
            LinearLayout card = column(12);
            card.setBackgroundColor(Color.WHITE);
            LinearLayout.LayoutParams cardSize = new LinearLayout.LayoutParams(-1, -2);
            cardSize.bottomMargin = dp(10);
            page.addView(card, cardSize);
            label(card, device.name(), 19);
            label(card, device.host() + ":" + device.port(), 14);
            LinearLayout actions = new LinearLayout(this);
            card.addView(actions);
            button(actions, tr("Wake", "唤醒"), true, view -> wake(device)).setEnabled(!sending);
            button(actions, tr("Edit", "编辑"), false, view -> edit(index)).setEnabled(!sending);
            button(actions, tr("Delete", "删除"), false, view -> delete(index)).setEnabled(!sending);
        }
    }

    private EditText field(LinearLayout form, String title, String value, int type) {
        TextView caption = label(form, title, 14);
        EditText input = new EditText(this);
        input.setId(View.generateViewId());
        caption.setLabelFor(input.getId());
        input.setSingleLine(true);
        input.setInputType(type);
        input.setText(value);
        form.addView(input);
        return input;
    }

    private void edit(int index) {
        if (index < 0 && devices.size() >= LIMIT) return;
        Device original = index < 0 ? new Device("", "", "255.255.255.255", "255.255.255.255", 9, true) : devices.get(index);
        ScrollView scroll = new ScrollView(this);
        LinearLayout form = column(20);
        scroll.addView(form);
        EditText name = field(form, tr("Computer name", "电脑名称"), original.name(), InputType.TYPE_CLASS_TEXT);
        EditText mac = field(form, tr("MAC address", "MAC 地址"), original.mac(), InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD | InputType.TYPE_CLASS_TEXT);
        Switch lan = new Switch(this);
        lan.setText(tr("LAN broadcast", "局域网广播"));
        lan.setChecked(original.lan());
        form.addView(lan);
        EditText host = field(form, tr("Hostname or IPv4 address", "域名或 IPv4 地址"), original.host(), InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        EditText mask = field(form, tr("Subnet mask", "子网掩码"), original.mask(), InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        EditText port = field(form, tr("UDP port", "UDP 端口"), Integer.toString(original.port()), InputType.TYPE_CLASS_NUMBER);
        lan.setOnCheckedChangeListener((view, checked) -> {
            if (checked && host.length() == 0) host.setText("255.255.255.255");
            if (!checked && host.getText().toString().equals("255.255.255.255")) host.setText("");
        });
        AlertDialog dialog = new AlertDialog.Builder(this)
            .setTitle(index < 0 ? tr("Add computer", "新增电脑") : tr("Edit computer", "编辑电脑"))
            .setView(scroll)
            .setNegativeButton(tr("Cancel", "取消"), null)
            .setPositiveButton(tr("Save", "保存"), null)
            .create();
        dialog.show();
        dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(view -> {
            String computer = name.getText().toString().trim();
            String hardware = mac.getText().toString().trim();
            String address = host.getText().toString().trim();
            String subnet = mask.getText().toString().trim();
            if (computer.isEmpty() || computer.length() > 64) {
                name.setError(tr("Enter a name of up to 64 characters.", "请输入不超过 64 字符的名称。"));
                return;
            }
            for (int i = 0; i < devices.size(); i++) {
                if (i != index && devices.get(i).name().equalsIgnoreCase(computer)) {
                    name.setError(tr("Name already in use.", "名称已被使用。"));
                    return;
                }
            }
            if (!hardware.matches("(?i)(?:[0-9a-f]{12}|[0-9a-f]{2}([:-])(?:[0-9a-f]{2}\\1){4}[0-9a-f]{2})")) {
                mac.setError(tr("Enter a valid MAC address.", "请输入有效的 MAC 地址。"));
                return;
            }
            if (ipv4(address) == null && (lan.isChecked() || !address.matches("(?i)(?=.{1,253}$)(?=.*[a-z])[a-z0-9](?:[a-z0-9.-]*[a-z0-9])?"))) {
                host.setError(tr("Enter a valid destination.", "请输入有效的目标地址。"));
                return;
            }
            byte[] subnetBytes = ipv4(subnet);
            long maskBits = 0;
            if (subnetBytes != null) {
                for (byte octet : subnetBytes) maskBits = (maskBits << 8) | (octet & 255);
            }
            long hostBits = maskBits ^ 0xffffffffL;
            if (subnetBytes == null || (hostBits & (hostBits + 1)) != 0) {
                mask.setError(tr("Enter a valid subnet mask.", "请输入有效的子网掩码。"));
                return;
            }
            int udp;
            try {
                udp = Integer.parseInt(port.getText().toString());
                if (udp < 1 || udp > 65535) throw new NumberFormatException();
            } catch (NumberFormatException error) {
                port.setError(tr("Enter a port from 1 to 65535.", "请输入 1 到 65535 之间的端口。"));
                return;
            }
            List<Device> next = new ArrayList<>(devices);
            Device updated = new Device(computer, hardware, address, subnet, udp, lan.isChecked());
            if (index < 0) next.add(updated);
            else next.set(index, updated);
            if (save(next)) dialog.dismiss();
        });
    }

    private void delete(int index) {
        new AlertDialog.Builder(this)
            .setMessage(tr("Delete ", "删除 ") + devices.get(index).name() + "?")
            .setNegativeButton(tr("Cancel", "取消"), null)
            .setPositiveButton(tr("Delete", "删除"), (dialog, which) -> {
                List<Device> next = new ArrayList<>(devices);
                next.remove(index);
                save(next);
            }).show();
    }

    private boolean save(List<Device> next) {
        try {
            JSONArray result = new JSONArray();
            for (Device device : next) {
                result.put(new JSONObject().put("name", device.name()).put("mac", device.mac())
                    .put("host", device.host()).put("mask", device.mask())
                    .put("port", device.port()).put("lan", device.lan()));
            }
            if (preferences.edit().putString("list", result.toString()).commit()) {
                devices.clear();
                devices.addAll(next);
                render();
                return true;
            }
        } catch (JSONException ignored) {
            // The same storage error is shown for encoding and write failures.
        }
        Toast.makeText(this, tr("Could not save changes.", "无法保存更改。"), Toast.LENGTH_LONG).show();
        return false;
    }

    private void wake(Device device) {
        sending = true;
        render();
        status.setText(tr("Sending to ", "正在发送给 ") + device.name() + "…");
        new Thread(() -> {
            String result;
            try {
                send(device);
                result = tr("Wake packet sent for ", "已发送唤醒包给 ") + device.name();
            } catch (UnknownHostException error) {
                result = tr("Could not resolve ", "无法解析 ") + device.host();
            } catch (Exception error) {
                result = tr("Could not send wake packet for ", "无法发送唤醒包给 ") + device.name();
            }
            String message = result;
            runOnUiThread(() -> {
                if (isDestroyed() || isFinishing()) return;
                sending = false;
                render();
                status.setText(message);
            });
        }, "wake-packet").start();
    }

    private static byte[] ipv4(String address) {
        String[] parts = address.split("\\.", -1);
        if (parts.length != 4) return null;
        byte[] result = new byte[4];
        for (int i = 0; i < parts.length; i++) {
            if (!parts[i].matches("[0-9]{1,3}")) return null;
            int value = Integer.parseInt(parts[i]);
            if (value > 255) return null;
            result[i] = (byte) value;
        }
        return result;
    }

    private static void send(Device device) throws Exception {
        byte[] destination = ipv4(device.host());
        if (destination == null && !device.lan()) {
            for (InetAddress address : InetAddress.getAllByName(device.host())) {
                if (address instanceof Inet4Address) {
                    destination = address.getAddressBytes();
                    break;
                }
            }
        }
        if (destination == null) throw new UnknownHostException(device.host());
        byte[] subnet = ipv4(device.mask());
        for (int i = 0; i < 4; i++) destination[i] |= (byte) ~subnet[i];
        String mac = device.mac().replace(":", "").replace("-", "");
        byte[] packet = new byte[102];
        for (int i = 0; i < 6; i++) {
            packet[i] = (byte) 255;
            byte value = (byte) Integer.parseInt(mac.substring(i * 2, i * 2 + 2), 16);
            for (int copy = 1; copy <= 16; copy++) packet[copy * 6 + i] = value;
        }
        try (DatagramSocket socket = new DatagramSocket()) {
            socket.setBroadcast(true);
            socket.send(new DatagramPacket(packet, packet.length, InetAddress.getByAddress(destination), device.port()));
        }
    }
}
