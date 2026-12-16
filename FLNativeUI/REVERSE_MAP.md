# Reverse-engineering map (supplied Freelancer.exe)

SHA-256: 74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a. PE32 x86 base 0x400000, timestamp 0x00534d69, SizeOfImage 0x286000.

| VA | Reconstructed role | Evidence |
|---|---|---|
| 59DB20 | Create(name,class,parent,config), cdecl 4 args | registry walk 67DCEC, vtable factory, copies object name (31 max) |
| 59DA10 | Find by instance name | registered object list 67DBE8, compares object+18 |
| 59D9C0 | Find by class name | object+10 |
| 59E080 | UI tick(double), cdecl | walks registered root objects, parent+4==null, vtable+2C/+30 |
| 5B2938 | ordinary main UI call site | direct E8 43 B7 FE FF; caller 5B2890 from 5B3378 |
| 43D170 | top-level BriefingParentWindow creation | Create(BriefingParentWindow,StaticControl,null,null), 43D19B; init 43D222 |
| 588540 | StaticControl init | local pos +A8, other Vec +B4, 15 stack args |
| 5896B0 | parent position, StaticControl | +2E0, +60, recursively calls child vtable+14 |
| 43D2A0 | recursive stock UI teardown | children, vtable+28, deleting destructor |
| 5A0E30 | TextControl factory | 229 direct call sites, vtable 5E4F24 |
| 58B360 | TextControl message handler | vtable+A8, text op 1D (also proven in Warehouse) |
| 5A0E90 | EditControl factory | QuantityEdit call 481DFE; numeric limit 8 via op 43 at 481E12 |
| 5A1900 | UITextEdit factory | LoadSave_Edit2 at 486739, class vtable 5E5BD4 |
| 57BDB0 | set native edit max length | writes +510 if nonnegative; stock uses 30 at 486748 |
| 57C750 | native edit activation | stock 486753 |
| 5A1950 | RichTextWireButtonControl factory | prompt at 472E66; instance vtable 5E622C |
| 5A1870 | UICycle factory | video_mode_cycle call 4AA8CD; option setup still under study |
| 59C270 | UIListBox registration | factory 59C7A0, parser 592D98; creation parameters not yet established |
| 467810 / 4679AE | UIScrollTable instances | BroadcastList / PrivateList in chat; row callback 4650F0, 58F740 binds callback |

Control layout (common): +04 parent, +08 sibling, +0C first child, +10 class name pointer, +14 instance name length, +18 name[32], +60 inherited position, +6C visibility/input flag bits (1/2), +A8 local position for TextControl/StaticControl. +A8 is NOT a universal coordinate field: UITextEdit uses 579C40 and +47C. StaticControl has 45 vtable slots, 5E4D7C through 5E4E2C, next bytes 5E4E30 are data. Only the probe instance receives a private event dispatcher.

Static analysis is not live validation. In particular the model/frame positioning, text button event, parentless root's actual keyboard behavior and scene teardown need in-game verification. Do not claim a complete decompilation or recovered original source.
