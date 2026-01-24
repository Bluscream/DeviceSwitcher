using System;
using System.Collections.Generic;
using System.Windows.Forms;
using ControllerSwitcher.App.Models;

namespace ControllerSwitcher.App.UI;

/// <summary>
/// Builds context menu for the system tray icon
/// </summary>
public class TrayMenuBuilder
{
    /// <summary>
    /// Builds a context menu strip from the list of controller devices
    /// </summary>
    public ContextMenuStrip BuildMenu(
        List<ControllerDevice> devices,
        EventHandler? exitHandler,
        Action<ControllerDevice>? deviceClickHandler,
        EventHandler? enableAllHandler)
    {
        var menu = new ContextMenuStrip();

        // Add separator at the top
        menu.Items.Add(new ToolStripSeparator());

        // Add "Enable all" menu item
        var enableAllItem = new ToolStripMenuItem("Enable all");
        if (enableAllHandler != null)
        {
            enableAllItem.Click += enableAllHandler;
        }
        menu.Items.Add(enableAllItem);

        // Add separator before device list
        menu.Items.Add(new ToolStripSeparator());

        // Add device menu items
        foreach (var device in devices)
        {
            var menuItem = new ToolStripMenuItem
            {
                Text = GetDeviceMenuText(device),
                Tag = device,
                Checked = device.IsEnabled
            };

            if (deviceClickHandler != null)
            {
                menuItem.Click += (sender, e) =>
                {
                    if (sender is ToolStripMenuItem item && item.Tag is ControllerDevice dev)
                    {
                        deviceClickHandler(dev);
                    }
                };
            }

            menu.Items.Add(menuItem);
        }

        // Add separator if there are devices
        if (devices.Count > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
        }

        // Add exit item
        var exitItem = new ToolStripMenuItem("Exit");
        if (exitHandler != null)
        {
            exitItem.Click += exitHandler;
        }
        menu.Items.Add(exitItem);

        return menu;
    }

    /// <summary>
    /// Updates the menu items to reflect current device states
    /// </summary>
    public void UpdateMenu(ContextMenuStrip menu, List<ControllerDevice> devices)
    {
        foreach (ToolStripItem item in menu.Items)
        {
            if (item is ToolStripMenuItem menuItem && menuItem.Tag is ControllerDevice device)
            {
                menuItem.Text = GetDeviceMenuText(device);
                menuItem.Checked = device.IsEnabled;
            }
        }
    }

    /// <summary>
    /// Gets the display text for a device menu item
    /// </summary>
    private string GetDeviceMenuText(ControllerDevice device)
    {
        return device.DisplayName;
    }
}
