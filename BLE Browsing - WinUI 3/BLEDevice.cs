using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLE_Browsing___WinUI_3
{
    public class BLEDevice
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public short Rssi { get; set; }
        public ulong BluetoothAddress { get; set; }
    }
}
