using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.Security.Cryptography.Core;
using System.Collections.ObjectModel;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace BLE_Browsing___WinUI_3
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        public BluetoothLEAdvertisementWatcher watcher;

        private readonly HashSet<ulong> _seenDevices = new();

        private readonly ObservableCollection<BLEDevice> _devices = new();
        public ObservableCollection<BLEDevice> Devices => _devices;

        private BLEDevice _selectedDevice;
        public BLEDevice SelectedDevice
        {
            get => _selectedDevice;
            set => _selectedDevice = value;
        }

        public BluetoothLEDevice connectedDevice;


        public MainWindow()
        {
            InitializeComponent();
            watcher = new BluetoothLEAdvertisementWatcher
            {
                ScanningMode = BluetoothLEScanningMode.Active
            };
            watcher.Received += OnAdvertisementReceived;
        }

        private async Task<bool> IsBluetoothAvailableAsync()
        {
            var radios = await Windows.Devices.Radios.Radio.GetRadiosAsync();

            var bluetoothRadio = radios.FirstOrDefault(r =>
                r.Kind == Windows.Devices.Radios.RadioKind.Bluetooth);

            return bluetoothRadio != null && bluetoothRadio.State == Windows.Devices.Radios.RadioState.On;
        }

        private static string FormatBluetoothAddress(ulong address)
        {
            return string.Join(":",
                address.ToString("X12")
                       .Chunk(2)
                       .Select(x => new string(x)));
        }

        private void OnAdvertisementReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
        {
            string localName = args.Advertisement.LocalName;
            string address = FormatBluetoothAddress(args.BluetoothAddress);

            // Filter
            // Local name starts with '@' and ends with '!' and is of 18 characters length
            // if (localName.Length != 18 || localName[0] != '@' || localName[17] != '!') return;

            // Deduplicate
            if (!_seenDevices.Add(args.BluetoothAddress))
                return;

            var device = new BLEDevice
            {
                Name = string.IsNullOrWhiteSpace(localName)
                        ? "(Unknown)"
                        : localName,
                Address = address,
                Rssi = args.RawSignalStrengthInDBm,
                BluetoothAddress = args.BluetoothAddress
            };

            DispatcherQueue.TryEnqueue(() =>
            {
                Debug.Print($"BLE Device - name: {localName}, MAC: {address}");
                _devices.Add(device);
            });
        }



        private void ShowStatus(InfoBarSeverity severity, string title, string message)
        {
            StatusBar.Severity = severity;
            StatusBar.Title = title;
            StatusBar.Message = message;
            StatusBar.IsOpen = true;
        }


        private async void Browsing_Start(object sender, RoutedEventArgs e)
        {
            DevicesList.Visibility = Visibility.Visible;
            _seenDevices.Clear();
            _devices.Clear(); 

            if (!await IsBluetoothAvailableAsync())
            {
                ShowStatus(
                    InfoBarSeverity.Error,
                    "Bluetooth Error",
                    "Bluetooth is not available on this device.\n" +
                    "Please connect a Bluetooth adapter or enable Bluetooth."
                );
                return;
            }

            ShowStatus(
                InfoBarSeverity.Success,
                "Scanning Started",
                "Bluetooth is available. Scanning for BLE devices..."
            );
            Debug.WriteLine("Scanning Started");

            watcher.Start();
        }


        private void Browsing_Stop (object sender, RoutedEventArgs e)
        {
            ShowStatus(InfoBarSeverity.Informational, "Scanning Stopped", "BLE Scanning stopped");
            Debug.WriteLine("Scanning Stopped");
            StatusText.Text = "Scanning Stopped";
            watcher.Stop();
        }

        private void Browsing_Stop()
        {
            ShowStatus(InfoBarSeverity.Informational, "Scanning Stopped", "BLE Scanning stopped");
            Debug.WriteLine("Scanning Stopped");
            StatusText.Text = "Scanning Stopped";
            watcher.Stop();
        }

        private void DevicesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            foreach (var item in e.RemovedItems)
                SetButtonVisibility(item, Visibility.Collapsed);

            foreach (var item in e.AddedItems)
                SetButtonVisibility(item, Visibility.Visible);
        }

        private void SetButtonVisibility(object item, Visibility visibility)
        {
            if (DevicesList.ContainerFromItem(item) is ListViewItem container)
            {
                var button = FindConnectButton(container);
                if (button != null)
                    button.Visibility = visibility;
            }
        }

        private Button FindConnectButton(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);

                if (child is Button btn && btn.Content?.ToString() == "Connect")
                    return btn;

                var found = FindConnectButton(child);
                if (found != null)
                    return found;
            }
            return null;
        }

        private async void Connect_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
                return;

            Browsing_Stop();

            ShowStatus(
                InfoBarSeverity.Informational,
                "Connecting",
                $"Connecting to {SelectedDevice.Name}..."
            );

            try
            {
                var bleDevice =
                    await BluetoothLEDevice.FromBluetoothAddressAsync(
                        SelectedDevice.BluetoothAddress);

                if (bleDevice == null)
                {
                    ShowStatus(
                        InfoBarSeverity.Error,
                        "Connection Failed",
                        "Unable to connect to the device."
                    );
                    return;
                }

                ShowStatus(
                    InfoBarSeverity.Success,
                    "Connected",
                    $"Connected to {bleDevice.Name}"
                );
                DevicesList.Visibility = Visibility.Collapsed;

                Debug.WriteLine($"Connected to {bleDevice.Name}");

                // OPTIONAL: fetch services
                await LoadGattServicesAsync(bleDevice);
            }
            catch (Exception ex)
            {
                ShowStatus(
                    InfoBarSeverity.Error,
                    "Error",
                    ex.Message
                );
            }
        }

        private async Task LoadGattServicesAsync(BluetoothLEDevice device)
        {
            var result = await device.GetGattServicesAsync();

            if (result.Status != Windows.Devices.Bluetooth.GenericAttributeProfile.GattCommunicationStatus.Success)
            {
                Debug.WriteLine("Failed to read services");
                return;
            }

            foreach (var service in result.Services)
            {
                Debug.WriteLine($"Service UUID: {service.Uuid}");
            }
        }


    }
}
