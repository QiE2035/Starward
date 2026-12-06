#!/usr/bin/env python3
"""Create a virtual gamepad through /dev/uinput and press one button on it.

The Linux port has no hardware gamepad on the build machine, so the device discovery and event decoding are
exercised against this stand-in. It registers a pad with the usual South/East/West/North buttons, waits a moment
for udev to expose the event node, then sends a single BTN_SOUTH press and stays alive so the test can read it.
"""

import argparse
import time

from evdev import UInput, AbsInfo, ecodes


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--name", default="Starward Virtual Pad")
    parser.add_argument("--hold", type=float, default=12.0, help="seconds to keep the device alive")
    args = parser.parse_args()

    capabilities = {
        ecodes.EV_KEY: [ecodes.BTN_SOUTH, ecodes.BTN_EAST, ecodes.BTN_WEST, ecodes.BTN_NORTH,
                        ecodes.BTN_TL, ecodes.BTN_TR, ecodes.BTN_SELECT, ecodes.BTN_START],
        ecodes.EV_ABS: [
            (ecodes.ABS_X, AbsInfo(0, -32768, 32767, 16, 128, 0)),
            (ecodes.ABS_Y, AbsInfo(0, -32768, 32767, 16, 128, 0)),
        ],
    }

    with UInput(capabilities, name=args.name, vendor=0x1234, product=0x5678, version=1) as pad:
        # udev needs a beat to create /dev/input/eventN after the device is registered.
        time.sleep(2.0)
        pad.write(ecodes.EV_KEY, ecodes.BTN_SOUTH, 1)
        pad.syn()
        time.sleep(0.3)
        pad.write(ecodes.EV_KEY, ecodes.BTN_SOUTH, 0)
        pad.syn()
        time.sleep(max(0.0, args.hold - 2.3))


if __name__ == "__main__":
    main()
