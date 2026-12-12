# Source Manifest — Real-World Manual Coaching Sample

Status: **REAL_WORLD_SAMPLE / NON_AUTHORITY**
Captured: 2026-12-11

## Preservation model

The six owner-provided uploads are the authoritative raw originals on the conversation/Project attachment surface.

The Developer repository workspace cannot directly mount the conversation `/mnt/data` filesystem, so this corpus preserves:

1. exact original filename;
2. attachment identity;
3. byte size;
4. SHA-256 digest;
5. page/line count;
6. a repository-readable extracted representation.

This is a provenance limitation, not a content inference. If a binary-level comparison is ever required, use the original attachment and verify it against the digest below.

| # | Original file | Attachment file id | Type | Size (bytes) | Extent | SHA-256 | Repository representation |
|---:|---|---|---|---:|---|---|---|
| 1 | `2.txt` | `file_0000000018008212a48b6231c7124177` | TXT | 61,899 | 1,481 lines | `6477720a3c327674eccfb803986ec56d631d379274a2ead6e88f6bb84b91cfa2` | `source-extracts/01-2.txt` |
| 2 | `شنبه (1).pdf` | `file_00000000924882128b77c801191a7ab1` | PDF | 85,071 | 4 pages | `18411c28b865e5a9f0b214375b0068c8bd45a1ba3dac18c8085064685b96788e` | `source-extracts/02-sample-pdf-1.txt` |
| 3 | `شنبه- (2).pdf` | `file_0000000063008212b17833e77a3280a1` | PDF | 633,378 | 4 pages | `49f0631904ff4e517a02cb5a3bc568e86ec020be5e050cc7f0752888911663ba` | `source-extracts/03-sample-pdf-2.txt` |
| 4 | `شنبه- (3).pdf` | `file_000000002e1c8212bd8a697337de27f7` | PDF | 191,411 | 5 pages | `18e0ed52276f4bae15bb0f611cbf8e6f26371e1f1d600ced56013e5d8b87e93a` | `source-extracts/04-sample-pdf-3.txt` |
| 5 | `شنبه-.pdf` | `file_000000005fd482128ec4e67074740398` | PDF | 210,013 | 4 pages | `3ba2db3b13863b339cb82ebb1f75a47c3c36f6e18eb744860a9fcfdf43a09a48` | `source-extracts/05-sample-pdf-4.txt` |
| 6 | `شنبه.pdf` | `file_0000000025208212879dc0e9aba28a60` | PDF | 162,736 | 4 pages | `611b19017397c9c72626e3032242c0c4d0742525a8c389f94c32e5646a6e5f1f` | `source-extracts/06-sample-pdf-5.txt` |

## Extraction warning

Persian RTL text extracted from some PDFs contains parser glyph artifacts. The raw PDF page image remains authoritative for exact typography/text where extraction is ambiguous.

The normalized dossier uses only content that is clear from the source text or rendered page images.
