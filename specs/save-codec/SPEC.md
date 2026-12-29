---
id: save-codec
type: module-design
title: GVAS save codec — byte-level property (de)serialisation
parent: architecture
status: active
---

# GVAS save codec — byte-level property (de)serialisation

Files: `BinaryReaderExtension.cs`, `BinaryWriterExtension.cs`, `GVASProperties.cs`, `StringExtension.cs`.

## Responsibility

Translate between GVAS bytes and property values. Strings are an `int32` length followed by NUL-terminated
characters. `ParseProperty` / `WriteProperty` switch over the property kinds the games emit — Bool, Name, Str,
Byte, Int, UInt32, Int16, Float, Enum, Struct (Quat / Vector / Guid / DateTime), Array, Map, Text, and Set (whose
members are always GUIDs) — and the
`GVASProperty` subclasses carry just enough shape for the writer to reproduce what the reader skipped:
`Name`, `Type`, `Value`, `Length`, the fixed `UnkBytes`, and `GetSelfByteLength()` built on
`StringExtension.GetUE4ByteLength`.

## Contract

- The reader and writer are **mirrors**: any layout discovered on one side must be applied to the other in the
  same change (see invariant 4 in [architecture](../../architecture.md)).
- Values encoded *inside an array* differ from named properties: no name/type prefix, and Bool, Byte and the
  numerics appear as bare values rather than wrapped in 5-byte or 10-byte envelopes.
- Fixed but unexplained byte runs are preserved verbatim, not interpreted — the 5-byte `UnkBytes` on most
  scalar properties, the 14-byte tail on `ByteProperty` (4 bytes + `"None"` + the value), and Bool's
  10-byte envelope whose value sits at index 8.

## Boundary

May know byte layout and nothing else: no file paths, no save sections or their semantics, no
`GameInfo` lookups, no UI types. It must not know what a "checkpoint" or an "outfit" is. Conversely, nothing
outside [save-document](../save-document/SPEC.md) may call it directly.

## Relevance to the newer save format

The post-Episode-3 container (flag 3: int32 length + zlib stream) is **not** this codec's concern — the decision
from [post-e3-save-format](../post-e3-save-format/SPEC.md) is that [save-document](../save-document/SPEC.md)
unwrinds the body before any bytes reach the property switch, and the codec is byte-identical for both generations
(only `UnkBytes` runs and sizes apply, unchanged by the container).
