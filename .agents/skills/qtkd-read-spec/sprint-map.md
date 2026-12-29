# Use case theo sprint trong Google Doc

Lập ngày 29/12/2026 từ cây tab của Doc. Doc còn được sửa, chạy lại `scripts/extract-uc.mjs` khi cần danh sách mới. Mở thẳng một tab bằng `?tab=<mã tab>`.

| Sprint | Tab | Mã tab | Use case |
| --- | --- | --- | --- |
| 1 | CUS khách hàng | `t.ob34w6rtimqg` | SYS-CUS-01 → 06 |
| 1 | CTR hợp đồng | `t.hds8ebngibfc` | SYS-CTR-01 → 11 |
| 1 | UC CHUNG | `t.d98z2p2xirbm` | UC-CHUNG-01 → 08 |
| 1 | ARE khu vực | `t.pip5l3pposjn` | SYS-ARE-01 → 05 |
| 2 | sys uc sprint 2 | `t.ersp2tyxt0qz` | SYS-AUTO-01 |
| 2 | s2_CUS khách hàng | `t.8ewne8mbqauf` | SYS-CUS-07 → 11 |
| 2 | PRC bảng giá | `t.vx95gfpqj18v` | SYS-PRC-01 → 13 |
| 2 | OUT sản lượng | `t.1ujzwouwfzqx` | SYS-OUT-01 → 07, 13 |
| 2 | s2_CTR hợp đồng | `t.6rmccgr7u8eq` | SYS-CTR-12 → 16; bổ sung 01 → 09 |
| 2 | s2_ARE khu vực | `t.j7k7dpp70kq4` | SYS-ARE-06 → 10 |
| 3 | s3_CTR hợp đồng | `t.b0pzn1eue1ty` | SYS-CTR-17 → 24 |
| 3 | s3_ARE khu vực | `t.jyt508e6oy0e` | SYS-ARE-11 → 16 |
| 3 | s3_PRC bảng giá | `t.d5opxbh278mq` | SYS-PRC-14 |
| 3 | s3_CUS khách hàng | `t.r1q9kkga7cm7` | SYS-CUS-14 → 16 |
| 3 | s3_OUT sản lượng | `t.7k3p4ixj5drf` | SYS-OUT-09, 10, 11, 14 |
| 3 | s3_PAY bảng thanh toán | `t.4i4udgttutrv` | SYS-PAY-01, 02-01, 02-02, 03, 04, 05, 07, 09, 12, 13, 14, 16 → 19 |
| 3 | sys uc sprint 3 (tab cha, bản tổng hợp) | `t.8z7fz9kjl8l3` | Các mã sprint 3 ở trên, trừ SYS-PAY-19; có SYS-PAY-02 thay cho 02-01, 02-02 |
| 3 | admin | `t.7y3k532n7r88` | SYS-ADM-01 → 05 |

## Khác với `docs/specs`

- Chỉ có trong repo: SYS-ADM-06, 07, 08; SYS-CTR-25 → 28; SYS-CUS-17; SYS-PRC-15.
- Chỉ có trong Doc: SYS-AUTO-01 (tự động cập nhật hiệu lực theo ngày); SYS-PAY-02-01 và 02-02 (mã cũ, đã gộp thành SYS-PAY-02).
