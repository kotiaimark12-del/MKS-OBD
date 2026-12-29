# EV & Hybrid protocol plan

## Architecture
UI (PySide6/PWA) → BatteryDiagnosticsService → read-only adapter provider →
transport (serial/ELM, CAN, ISO-TP, UDS, J2534) → exact vehicle/BMS profile →
decoder → shared battery model and report.

## Protocol families
- SAE J1979 / standardized OBD-II values where exposed.
- ISO 15765-4 CAN and ISO 15765-2 ISO-TP.
- ISO 14229 UDS for manufacturer-specific data where applicable.
- ISO 9141-2 / ISO 14230 KWP for some older vehicles.
- J2534 pass-thru where supported and appropriately licensed.

Protocol availability does not imply BMS access. ELM327 compatibility alone
does not guarantee access to OEM battery DIDs, cell voltages, or SOH.

## Profile requirements
For each exact model/variant: make, model, year range, market, powertrain,
battery pack, BMS ECU/addressing, transport, read-only identifier, response
length, byte order, scaling, offset, units, validity range, negative-response
handling, source/revision/license, adapter/firmware, and tested vehicle.

Never add guessed identifiers or undocumented scaling to production profiles.

## Source projects and research
- cantools: https://github.com/cantools/cantools
- python-can: https://python-can.readthedocs.io/
- can-isotp: https://can-isotp.readthedocs.io/
- udsoncan: https://udsoncan.readthedocs.io/
- Toyota hybrid service manual example: https://toyotamanuals.gitlab.io/PZ471-Z01S0-CA/htmlweb/rm/rm1076e/m_05_0653.pdf
- VW ID.3 BMS UDS research: https://www.sciencedirect.com/science/article/pii/S2590116822000133
- Kia Niro EV implementation example: https://github.com/marius-coding/obd2_tool

Respect project licenses and source-data terms before redistributing code or
vehicle definitions.
