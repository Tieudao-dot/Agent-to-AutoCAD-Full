using System.Collections.Generic;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Vietnamese labels for the tool status line of the palette. Nâng cấp đợt H9: each label is a key of the
    /// English table (L.Tr at the lookup, so a changed language shows at once); a test checks every label has English.
    /// </summary>
    public static class ToolLabels
    {
        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            ["ping"] = "Kiểm tra kết nối plugin",
            ["batch_execute"] = "Thực thi nhiều lệnh",
            ["draw_line"] = "Vẽ đoạn thẳng",
            ["draw_polyline"] = "Vẽ polyline",
            ["draw_circle"] = "Vẽ đường tròn",
            ["draw_arc"] = "Vẽ cung",
            ["draw_ellipse"] = "Vẽ ellipse",
            ["draw_spline"] = "Vẽ spline",
            ["draw_rectangle"] = "Vẽ hình chữ nhật",
            ["draw_polygon"] = "Vẽ đa giác",
            ["draw_point"] = "Vẽ điểm",
            ["draw_xline"] = "Vẽ đường trục",
            ["draw_ray"] = "Vẽ tia",
            ["draw_hatch"] = "Tô hatch",
            ["draw_wipeout"] = "Vẽ wipeout",
            ["draw_revcloud"] = "Vẽ mây sửa đổi",
            ["create_layer"] = "Tạo layer",
            ["list_layers"] = "Đọc danh sách layer",
            ["set_current_layer"] = "Đặt layer hiện hành",
            ["set_layer_props"] = "Sửa thuộc tính layer",
            ["create_text_style"] = "Tạo text style",
            ["create_dim_style"] = "Tạo dim style",
            ["set_current_styles"] = "Đặt style hiện hành",
            ["list_entities"] = "Liệt kê đối tượng",
            ["get_entity"] = "Đọc đối tượng",
            ["find_text"] = "Tìm text",
            ["measure_distance"] = "Đo khoảng cách",
            ["measure_area"] = "Đo diện tích",
            ["get_bounding_box"] = "Lấy khung bao",
            ["get_drawing_info"] = "Đọc thông tin bản vẽ",
            ["count_entities"] = "Đếm đối tượng",
            ["erase_entities"] = "Xóa đối tượng",
            ["move_entities"] = "Di chuyển",
            ["copy_entities"] = "Sao chép",
            ["rotate_entities"] = "Xoay",
            ["scale_entities"] = "Co giãn",
            ["mirror_entities"] = "Đối xứng",
            ["offset_entity"] = "Offset",
            ["array_rect"] = "Mảng chữ nhật",
            ["array_polar"] = "Mảng tròn",
            ["fillet_entities"] = "Bo góc",
            ["chamfer_entities"] = "Vát góc",
            ["explode_entities"] = "Phá khối",
            ["join_entities"] = "Nối đối tượng",
            ["set_entity_props"] = "Đổi thuộc tính",
            ["edit_text"] = "Sửa text",
            ["edit_polyline"] = "Sửa polyline",
            ["add_text"] = "Ghi text",
            ["add_mtext"] = "Ghi mtext",
            ["add_dim_linear"] = "Ghi kích thước",
            ["add_dim_aligned"] = "Ghi kích thước",
            ["add_dim_angular"] = "Ghi kích thước góc",
            ["add_dim_radial"] = "Ghi bán kính",
            ["add_dim_diameter"] = "Ghi đường kính",
            ["add_dim_ordinate"] = "Ghi tọa độ",
            ["add_dim_continue"] = "Ghi kích thước nối tiếp",
            ["add_dim_baseline"] = "Ghi kích thước từ đường chuẩn",
            ["add_mleader"] = "Ghi chú mleader",
            ["add_table"] = "Tạo bảng",
            ["define_block"] = "Định nghĩa block",
            ["insert_block"] = "Chèn block",
            ["list_block_defs"] = "Đọc danh sách block",
            ["get_block_attributes"] = "Đọc attribute",
            ["set_block_attributes"] = "Sửa attribute",
            ["set_dynamic_props"] = "Sửa dynamic block",
            ["zoom_extents"] = "Zoom toàn bộ",
            ["capture_view"] = "Nhìn bản vẽ (chụp ảnh kiểm tra)",
            ["zoom_window"] = "Zoom cửa sổ",
            ["regen"] = "Regen",
            ["save_drawing"] = "Lưu bản vẽ",
            ["purge_unused"] = "Purge",
            ["undo_last_turn"] = "Hoàn tác lượt trước",
            ["list_styles"] = "Đọc danh sách style",
            ["list_layouts"] = "Đọc danh sách layout",
            ["create_layout"] = "Tạo layout",
            ["set_current_layout"] = "Chuyển layout",
            ["delete_layout"] = "Xóa layout",
            ["add_viewport"] = "Tạo viewport",
            ["set_viewport"] = "Sửa viewport",
            ["plot_pdf"] = "In PDF",
            ["list_plot_media"] = "Đọc khổ giấy",
            ["attach_xref"] = "Gắn xref",
            ["list_xrefs"] = "Đọc danh sách xref",
            ["reload_xref"] = "Nạp lại xref",
            ["detach_xref"] = "Gỡ xref",
            ["bind_xref"] = "Bind xref",
            ["trim_entities"] = "Trim",
            ["extend_entities"] = "Extend",
            ["get_dynamic_props"] = "Đọc dynamic block",
            ["reset_dynamic_block"] = "Reset dynamic block",
            ["draw_solid"] = "Dựng khối 3D",
            ["build_railing"] = "Dựng lan can",
            ["build_stair"] = "Dựng cầu thang",
            ["build_roof"] = "Dựng mái",
            ["set_material"] = "Gán vật liệu",
            ["named_view"] = "Góc nhìn / ảnh render",
            ["draw_box"] = "Dựng khối hộp",
            ["draw_cylinder"] = "Dựng khối trụ / nón",
            ["draw_sphere"] = "Dựng khối cầu",
            ["draw_wedge"] = "Dựng khối nêm",
            ["draw_torus"] = "Dựng khối xuyến",
            ["draw_pyramid"] = "Dựng khối chóp",
            ["extrude"] = "Đùn biên dạng thành khối",
            ["revolve"] = "Xoay biên dạng thành khối",
            ["solid_union"] = "Cộng khối",
            ["solid_subtract"] = "Trừ khối",
            ["solid_intersect"] = "Giao khối",
            ["set_view_3d"] = "Đặt góc nhìn 3D",
            ["set_visual_style"] = "Đổi kiểu hiển thị",
            ["get_solid_info"] = "Đọc thông tin khối",
            // KT2-20 (13/11/2026): every labelled tool has a Vietnamese label (3D phases 2–3, nâng cấp đợt B, C, D)
            ["sweep"] = "Quét biên dạng theo đường",
            ["loft"] = "Dựng khối qua các mặt cắt",
            ["slice_solid"] = "Cắt khối bằng mặt phẳng",
            ["fillet_edges"] = "Bo cạnh khối",
            ["chamfer_edges"] = "Vát cạnh khối",
            ["shell_solid"] = "Làm rỗng khối",
            ["rotate_3d"] = "Xoay 3D",
            ["mirror_3d"] = "Đối xứng 3D",
            ["align"] = "Căn khối 3D",
            ["set_ucs"] = "Đặt UCS",
            ["reset_ucs"] = "Trả UCS về WCS",
            ["check_interference"] = "Kiểm tra va chạm",
            ["build_3d_from_plan"] = "Dựng 3D từ mặt bằng",
            ["section_view"] = "Vẽ mặt cắt",
            ["projection_view"] = "Vẽ hình chiếu",
            ["stretch_entities"] = "Kéo giãn",
            ["break_entity"] = "Bẻ gãy đường",
            ["lengthen_entity"] = "Kéo dài / rút ngắn đường",
            ["divide_entity"] = "Chia đều / đặt mốc",
            ["group_entities"] = "Nhóm đối tượng",
            ["match_properties"] = "Chép thuộc tính",
            ["dim_floor_plan"] = "Ghi kích thước mặt bằng",
            ["block_schedule"] = "Thống kê block",
            ["area_schedule"] = "Bảng diện tích",
            ["find_replace_text"] = "Tìm & thay chữ",
            ["build_beam"] = "Dựng dầm",
            ["presspull"] = "Kéo / ấn mặt khối",
            ["export_stl"] = "Xuất STL",
            ["export_drawing"] = "Xuất DXF / DWG / FBX",
            ["company_standard"] = "Chuẩn công ty", // nâng cấp đợt H4
            ["company_numbers"] = "Bộ chuẩn công ty: số", // nâng cấp đợt I1
            ["parameter_plan"] = "Kế hoạch thông số", // nâng cấp đợt I3
            ["batch_files"] = "Làm nhiều file", // nâng cấp đợt H5
            ["terrain"] = "Hạ tầng: điểm đo, đồng mức, trắc", // nâng cấp đợt H6
            ["draw_mep"] = "Vẽ ống MEP 3D", // nâng cấp đợt H7
            ["mep_report"] = "Thống kê / soát ống MEP", // nâng cấp đợt H7
            ["build_footing"] = "Dựng móng", // nâng cấp đợt H8
            ["draw_rebar"] = "Vẽ thép", // nâng cấp đợt H8
            ["rebar_schedule"] = "Bảng thống kê thép", // nâng cấp đợt H8
            ["volume_schedule"] = "Bảng khối lượng",
            ["setup_standards"] = "Thiết lập style chuẩn",
            ["create_sheet"] = "Tạo trang in có khung tên",
            ["insert_library_block"] = "Chèn block thư viện",
            ["layer_state"] = "Trạng thái layer",
            ["create_drawing_set"] = "Ra bộ hồ sơ", // nâng cấp đợt G1
            ["cost_estimate"] = "Lập dự toán", // nâng cấp đợt G3
            // nâng cấp đợt G2
            ["check_drawing"] = "Soát bản vẽ",
            ["trace_image"] = "Vẽ lại từ ảnh",
            ["fix_drawing"] = "Sửa lỗi bản vẽ",
            ["compare_drawings"] = "So sánh hai bản vẽ", // nâng cấp đợt H3
        };

        public static string Describe(string tool)
        {
            if (string.IsNullOrEmpty(tool)) return "";
            return Labels.TryGetValue(tool, out var l) ? Core.L.Tr(l) + " (" + tool + ")" : tool;
        }
    }
}
