using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using PineTree.PdfEngine;

namespace PineTree.Classes
{
    // Per-order settings, separate from the reusable ProcessRules templates.
    public sealed class OrderPostProcessSetting
    {
        public int SeqNo { get; set; }
        public string ProcessCode { get; set; }
        public PostProcessParameters Parameters { get; set; } = new PostProcessParameters();
        [ScriptIgnore] public string ProcessName { get { return NameFor(ProcessCode); } }
        public OrderPostProcessSetting Copy()
        {
            var serializer = new JavaScriptSerializer();
            var copy = serializer.Deserialize<OrderPostProcessSetting>(serializer.Serialize(this));
            if (copy.ProcessCode == "LOOP_SEW" && copy.Parameters?.LoopPlacements != null)
            {
                foreach (var placement in copy.Parameters.LoopPlacements)
                {
                    var edges = placement?.Edges;
                    if (placement?.TypeCode == "FOUR_CORNERS" && edges != null)
                        edges.TopMm = edges.BottomMm = edges.LeftMm = edges.RightMm = 0;
                }
            }
            return copy;
        }
        public static readonly string[] Codes = { "HOLE", "WOOD", "POLE_SEW", "HEM_SEW", "BAND_SEW", "ROPE_SEW", "CUT", "WOOD_TB", "AL_SCROLL", "LOOP_SEW" };
        private static readonly string[] Names = { "타공", "좌우각목", "봉미싱", "사방시접미싱", "밴드미싱", "사방줄미싱", "재단", "상하각목", "족자및쫄대", "끈고리미싱" };
        public static string NameFor(string code) { int i = Array.IndexOf(Codes, code); return i < 0 ? code : Names[i]; }
        public static string CodeForName(string name)
        {
            int index = Array.FindIndex(Names, item => string.Concat(item.Where(c => !char.IsWhiteSpace(c))) == string.Concat((name ?? string.Empty).Where(c => !char.IsWhiteSpace(c))));
            if(index < 0) throw new ArgumentException("지원하지 않는 후가공입니다: " + name);
            return Codes[index];
        }
        public static OrderPostProcessSetting Create(string code)
        {
            var item = new OrderPostProcessSetting { ProcessCode = code };
            item.Parameters.TypeCode = OptionsFor(code)[0];
            if (code == "HEM_SEW") item.Parameters.DimensionMm = item.Parameters.HemMarginMm();
            return item;
        }
        public static string[] OptionsFor(string code)
        {
            switch (code)
            {
                case "HOLE": return new[] { "FOUR_CORNERS", "CUSTOM_SPACING" };
                case "WOOD": return new[] { "LEFT_RIGHT", "TOP_BOTTOM" };
                case "WOOD_TB": return new[] { "TOP_BOTTOM" };
                case "POLE_SEW": return new[] { "LEFT_RIGHT", "TOP_BOTTOM", "TOP", "BOTTOM", "ROUND" };
                case "LOOP_SEW": return new[] { "CORNERS", "EDGE_MIDPOINTS", "BOTH", "FOUR_CORNERS" };
                case "HEM_SEW": case "BAND_SEW": return new[] { "SINGLE", "DOUBLE" };
                case "ROPE_SEW": return new[] { "ROPE_5", "ROPE_8" };
                case "CUT": return new[] { "NORMAL", "EXACT" };
                case "AL_SCROLL": return new[] { "TOP_BOTTOM" };
                default: throw new ArgumentException("지원하지 않는 후가공입니다: " + code);
            }
        }
        public void Validate()
        {
            if (Parameters == null || !OptionsFor(ProcessCode).Contains(Parameters.TypeCode)) throw new ArgumentException("후가공 종류를 선택해주세요.");
            var p = Parameters;
            if (ProcessCode == "CUT" || ProcessCode == "AL_SCROLL")
            {
                if (p.LineWidthMm <= 0 || p.LineWidthMm > 10)
                    throw new ArgumentException("재단선 두께는 0 초과 10mm 이하로 입력해주세요.");
                if (p.ColorMode != "SPOT" && (ProcessCode != "CUT" || p.ColorMode != "BLACK"))
                    throw new ArgumentException("재단선 색상방식을 선택해주세요.");
                if (p.ColorMode == "SPOT" && (string.IsNullOrWhiteSpace(p.SpotColorName)
                    || p.SpotColorName.Length > 100 || p.SpotColorName.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0))
                    throw new ArgumentException("별색 이름은 100자 이내로 입력해주세요.");
                if (ProcessCode == "AL_SCROLL" && (p.ScrollTopMm < 0 || p.ScrollBottomMm < 0 || p.ScrollTopMm > 100000 || p.ScrollBottomMm > 100000))
                    throw new ArgumentException("족자및쫄대 상·하 여백은 0 이상 100,000mm 이하로 입력해주세요.");
                foreach (decimal? inset in new[] { p.CutInsetTopMm, p.CutInsetBottomMm, p.CutInsetLeftMm, p.CutInsetRightMm })
                    if (inset.HasValue && (inset.Value < -100000 || inset.Value > 100000))
                        throw new ArgumentException("재단 여백은 -100,000mm 이상 100,000mm 이하로 입력해주세요.");
            }
            else if (ProcessCode == "HOLE")
            {
                foreach (string color in new[] { p.HoleBackgroundColor, p.HoleMarkerColor })
                    if (color != null && !System.Text.RegularExpressions.Regex.IsMatch(color, @"\A#[0-9a-fA-F]{6}\z"))
                        throw new ArgumentException("타공 색상은 #RRGGBB 형식이어야 합니다.");
                if (p.HoleMarkKind != "DOT" && p.HoleMarkKind != "CROSS") throw new ArgumentException("타공 마크종류를 선택해주세요.");
                foreach (var placement in p.GetHolePlacements())
                {
                    if (placement == null) throw new ArgumentException("타공 배치가 비어 있습니다.");
                    placement.Validate();
                }
            }
            else if (ProcessCode == "WOOD" || ProcessCode == "WOOD_TB")
            {
                decimal extra = p.ExtraLineMm ?? p.DimensionMm;
                if (extra < 0 || extra > 100000 || p.DesignLineMm < 0 || (p.MakeDesignLine && p.DesignLineMm > extra))
                    throw new ArgumentException("각목 여분선은 0 이상으로 입력하고, 디자인선 이격은 추가 여백 이내로 입력해주세요.");
                if ((p.ExtraLineThicknessMm.HasValue && (p.ExtraLineThicknessMm <= 0 || p.ExtraLineThicknessMm > 100000))
                    || (p.DesignLineThicknessMm.HasValue && (p.DesignLineThicknessMm <= 0 || p.DesignLineThicknessMm > 100000)))
                    throw new ArgumentException("여분선과 디자인선의 두께는 0 초과 100,000mm 이하로 입력해주세요.");
            }
            else if (ProcessCode == "ROPE_SEW")
            {
                foreach (decimal value in new[] { p.RopeMargin(p.RopeTopMm), p.RopeMargin(p.RopeBottomMm), p.RopeMargin(p.RopeLeftMm), p.RopeMargin(p.RopeRightMm) })
                    if (value <= 0 || value > 100000) throw new ArgumentException("사방줄미싱의 상·하·좌·우 간격은 모두 0 초과 100,000mm 이하로 입력해주세요.");
            }
            else if (ProcessCode == "HEM_SEW") p.ToHemSewSettings().Validate();
            else if (ProcessCode == "POLE_SEW") p.ToPoleSewSettings().Validate();
            else if (ProcessCode == "LOOP_SEW") p.ToLoopSewSettings().Validate();
            else if (p.DimensionMm <= 0 || p.DimensionMm > 100000) throw new ArgumentException("후가공 치수(mm)는 0 초과 100,000 이하로 입력해주세요.");
            if (ProcessCode == "BAND_SEW") PdfBandSewSettings.ValidateLineColor(p.BandLineColor ?? "#000000");
        }
        public int GetMarkCount(decimal width, decimal height)
        {
            return GetMarkCountForImage(width, height, width, height);
        }
        public int GetMarkCountForImage(decimal width, decimal height, decimal imageWidth, decimal imageHeight)
        {
            if (ProcessCode != "HOLE") return 0;
            Validate(); var p = Parameters;
            return HoleMarkPlacement.GetTotalMarkCount(p.GetHolePlacements(), (double)width, (double)height, (double)imageWidth, (double)imageHeight);
        }
        public string Summary(decimal width, decimal height)
        {
            return SummaryForImage(width, height, width, height);
        }
        public string SummaryForImage(decimal width, decimal height, decimal imageWidth, decimal imageHeight)
        {
            return SummaryForImage(width, height, imageWidth, imageHeight, cutlineFromImage: false);
        }
        internal string SummaryForImage(decimal width, decimal height, decimal imageWidth, decimal imageHeight, bool cutlineFromImage)
        {
            var p = Parameters;
            if (ProcessCode == "AL_SCROLL") return string.Format("상 여백 {0:0.###}·하 여백 {1:0.###}mm / 재단선 {2:0.###}mm / 별색 {3}", p.ScrollTopMm, p.ScrollBottomMm, p.LineWidthMm, p.SpotColorName);
            if (ProcessCode == "CUT" && cutlineFromImage && !p.FromSource)
                return string.Format("이미지 경계 기준 / 선두께 {0:0.###}mm(완성 기준) / 여백 상 {1:0.###}·하 {2:0.###}·좌 {3:0.###}·우 {4:0.###}mm / 이미지 경계선 {5}",
                    p.LineWidthMm, p.CutInsetTopMm ?? 0m, p.CutInsetBottomMm ?? 0m, p.CutInsetLeftMm ?? 0m, p.CutInsetRightMm ?? 0m,
                    p.ShowImageBorder ? "표시" : "숨김");
            if (ProcessCode == "CUT" && p.HasCutInsets()) return string.Format("방향별 재단 / {0:0.###}mm / 여백 상 {1:0.###}·하 {2:0.###}·좌 {3:0.###}·우 {4:0.###}mm{5}",
                p.LineWidthMm, p.CutInsetTopMm ?? 0m, p.CutInsetBottomMm ?? 0m, p.CutInsetLeftMm ?? 0m, p.CutInsetRightMm ?? 0m, p.FromSource ? " (원본 포함)" : "");
            if (ProcessCode == "CUT") return string.Format("{0} / 사방 외곽선 / {1:0.###}mm / 별색 {2}{3}", p.TypeCode == "EXACT" ? "정재단" : "일반 재단", p.LineWidthMm, p.SpotColorName, p.FromSource ? " (원본 포함)" : "");
            if (ProcessCode == "HOLE")
            {
                if (p.HolePlacements != null)
                {
                    string total;
                    try { total = width > 0 && height > 0 ? $" / {GetMarkCountForImage(width, height, imageWidth, imageHeight)}개" : ""; }
                    catch (ArgumentException) { total = " / 치수 확인 필요"; }
                    return $"타공 배치 {p.HolePlacements.Count}건{total} / {(p.HoleMarkKind == "CROSS" ? "십자마크" : "점")}";
                }
                var edges = p.GetHoleEdges();
                string count;
                try { count = !edges.HasEnabledEdge() ? "0개" : width > 0 && height > 0 ? GetMarkCount(width, height) + "개" : "개수: 치수 입력 후 계산"; }
                catch (ArgumentException) { count = "치수 확인 필요"; }
                string positions = string.Join("·", new[] {
                    edges.LeftEnabled ? $"좌 {edges.LeftMm:0.###}" : null,
                    edges.RightEnabled ? $"우 {edges.RightMm:0.###}" : null,
                    edges.TopEnabled ? $"상 {edges.TopMm:0.###}" : null,
                    edges.BottomEnabled ? $"하 {edges.BottomMm:0.###}" : null
                }.Where(x => x != null));
                string layout = p.TypeCode == "FOUR_CORNERS" ? "사방타공" : $"최대 {p.HoleSpacingMm:0.###}mm 간격";
                return $"{layout} / {count} / {(edges.HasEnabledEdge() ? "재단선 기준 " + positions + "mm" : "선택한 방향 없음")} / {(p.HoleMarkKind == "CROSS" ? "십자마크" : "점")}";
            }
            if (ProcessCode == "WOOD" || ProcessCode == "WOOD_TB") return string.Format("{0} 여분 각 {1:0.###}mm{3} / 디자인선 {2}{4}",
                ProcessCode == "WOOD_TB" ? "상하" : "좌우", p.ExtraLineMm ?? p.DimensionMm, p.MakeDesignLine ? p.DesignLineMm.ToString("0.###") + "mm" : "없음",
                p.ExtraLineThicknessMm.HasValue ? " (두께 " + p.ExtraLineThicknessMm.Value.ToString("0.###") + "mm)" : "",
                p.MakeDesignLine && p.DesignLineThicknessMm.HasValue ? " (두께 " + p.DesignLineThicknessMm.Value.ToString("0.###") + "mm)" : "");
            if (ProcessCode == "ROPE_SEW") return string.Format("{0} / 상 {1:0.###}·하 {2:0.###}·좌 {3:0.###}·우 {4:0.###}mm",
                p.TypeCode == "ROPE_8" ? "8mm 로프미싱" : "5mm 로프미싱", p.RopeMargin(p.RopeTopMm), p.RopeMargin(p.RopeBottomMm), p.RopeMargin(p.RopeLeftMm), p.RopeMargin(p.RopeRightMm));
            if (ProcessCode == "HEM_SEW") return string.Format("{0} / 사방 여유 각 {1:0.###}mm / 검정 안내선",
                p.TypeCode == "DOUBLE" ? "2번 말아 미싱" : "1번 말아 미싱", p.HemMarginMm())
                + (p.MakeDesignLine ? $" / 디자인선 {p.HemDesignLineColor ?? "#000000"}" : "");
            if (ProcessCode == "BAND_SEW") return string.Format("{0}번말아서 밴드미싱 / 사방 각 {1:0.###}mm / {2}",
                p.TypeCode == "DOUBLE" ? 2 : 1, p.DimensionMm, p.BandLineColor ?? "#000000");
            if (ProcessCode == "LOOP_SEW")
            {
                var loop = p.ToLoopSewSettings();
                string placement = loop.TypeCode == "FOUR_CORNERS" ? $"끈고리 배치 {loop.Placements?.Count ?? 0}건" :
                    loop.TypeCode == "CORNERS" ? "모서리" : loop.TypeCode == "EDGE_MIDPOINTS" ? "상하좌우" : "모서리+상하좌우";
                string count;
                try
                {
                    bool awaitingSize = loop.Placements != null && loop.Placements.Any(row =>
                        (imageWidth <= 0 && (row?.TopRun?.Mode == "FIXED" || row?.BottomRun?.Mode == "FIXED")) ||
                        (imageHeight <= 0 && (row?.LeftRun?.Mode == "FIXED" || row?.RightRun?.Mode == "FIXED")));
                    count = awaitingSize ? "이미지 치수 입력 후 계산" : $"{loop.GetMarkCount((double)imageWidth, (double)imageHeight)}개";
                }
                catch (ArgumentException) { count = "치수 확인 필요"; }
                return $"{placement} / {count} / 바깥 {loop.OuterColor} / 안쪽 {loop.InnerColor}";
            }
            var pole = p.ToPoleSewSettings();
            var labels = new[] { "좌·우 봉미싱", "상·하 봉미싱", "상단만 봉미싱", "하단만 봉미싱", "원형 족자봉" };
            int index = Array.IndexOf(OptionsFor(ProcessCode), p.TypeCode);
            string offsets = string.Join("·", new[] {
                pole.TopMm.HasValue ? $"상 {pole.TopMm:0.###}" : null,
                pole.BottomMm.HasValue ? $"하 {pole.BottomMm:0.###}" : null,
                pole.LeftMm.HasValue ? $"좌 {pole.LeftMm:0.###}" : null,
                pole.RightMm.HasValue ? $"우 {pole.RightMm:0.###}" : null
            }.Where(x => x != null));
            return $"{(index < 0 ? p.TypeCode : labels[index])} / {offsets}mm / {pole.SlitColor ?? pole.LineColor}"
                + (pole.SlitColor != null ? " / 절개선" : "")
                + (pole.MakeDesignLine ? $" / 디자인선 {pole.LineColor}" : "");
        }
        public static List<OrderPostProcessSetting> CopyList(IEnumerable<OrderPostProcessSetting> items)
        {
            var result = items == null ? new List<OrderPostProcessSetting>() : items.Select(x => x.Copy()).ToList();
            for(int i=0;i<result.Count;i++) {
                // Previously stored WOOD/TOP_BOTTOM settings now use the dedicated dialog.
                if(result[i].ProcessCode == "WOOD" && result[i].Parameters.TypeCode == "TOP_BOTTOM") result[i].ProcessCode = "WOOD_TB";
                result[i].SeqNo = i+1;
            }
            return result;
        }
        public static void ValidateList(IEnumerable<OrderPostProcessSetting> items)
        {
            var single = new HashSet<string>();
            foreach(var item in items) {
                if(item == null) throw new ArgumentException("후가공 설정이 비어 있습니다.");
                item.Validate();
                if (item.ProcessCode == "LOOP_SEW" && !single.Add(item.ProcessCode))
                    throw new ArgumentException("끈고리미싱은 한 건만 등록할 수 있습니다. 기존 행을 더블클릭하면 수정할 수 있습니다.");
                if ((item.ProcessCode == "CUT" || item.ProcessCode == "HOLE" || item.ProcessCode == "WOOD" || item.ProcessCode == "WOOD_TB" || item.ProcessCode == "AL_SCROLL") && !single.Add(item.ProcessCode))
                    throw new ArgumentException("재단·타공·좌우각목·상하각목·족자및쫄대는 각각 한 건씩 등록해주세요. 기존 행을 더블클릭하면 수정할 수 있습니다.");
            }
        }
    }
    public sealed class PostProcessParameters
    {
        public string TypeCode { get; set; }
        public decimal DimensionMm { get; set; }
        public decimal HemMarginMm() { return TypeCode == "DOUBLE" ? 30m : 15m; }
        public string HemDesignLineColor { get; set; } = "#000000";
        internal PdfHemSewSettings ToHemSewSettings(decimal sourceScale = 1m)
        {
            return new PdfHemSewSettings {
                TypeCode = TypeCode,
                LineThicknessMm = (double)(.06m * sourceScale),
                DesignLineColor = MakeDesignLine ? HemDesignLineColor ?? "#000000" : null
            };
        }
        public string LoopOuterColor { get; set; } = "#FFFFFF";
        public string LoopInnerColor { get; set; } = "#000000";
        public List<HoleMarkPlacement> LoopPlacements { get; set; }

        internal PdfLoopSewSettings ToLoopSewSettings()
        {
            return new PdfLoopSewSettings { TypeCode = TypeCode, OuterColor = LoopOuterColor,
                InnerColor = LoopInnerColor, Placements = LoopPlacements };
        }

        public string BandLineColor { get; set; } = "#000000";
        public decimal? RopeTopMm { get; set; }
        public decimal? RopeBottomMm { get; set; }
        public decimal? RopeLeftMm { get; set; }
        public decimal? RopeRightMm { get; set; }
        public decimal RopeMargin(decimal? value) { return value ?? (DimensionMm > 0 ? DimensionMm : 15m); }
        // Null reads the old WOOD DimensionMm value; zero is an explicit no-margin setting.
        public decimal? ExtraLineMm { get; set; }
        public bool MakeDesignLine { get; set; }
        public decimal DesignLineMm { get; set; }
        // Missing values preserve the original PDF guide thickness for existing orders.
        public decimal? ExtraLineThicknessMm { get; set; }
        public decimal? DesignLineThicknessMm { get; set; }
        public bool MakeSlit { get; set; }
        public decimal? PoleTopMm { get; set; }
        public decimal? PoleBottomMm { get; set; }
        public decimal? PoleLeftMm { get; set; }
        public decimal? PoleRightMm { get; set; }
        public string PoleLineColor { get; set; } = "#000000";
        public string PoleSlitColor { get; set; }

        internal bool PoleTopEnabled() => TypeCode == "TOP_BOTTOM" || TypeCode == "TOP";
        internal bool PoleBottomEnabled() => TypeCode == "TOP_BOTTOM" || TypeCode == "BOTTOM";
        internal bool PoleSidesEnabled() => TypeCode == "LEFT_RIGHT" || TypeCode == "ROUND";

        internal PdfPoleSewSettings ToPoleSewSettings(decimal sourceScale = 1m)
        {
            // Orders saved before directional inputs have one common distance.
            double? Offset(bool enabled, decimal? value) => enabled ? (double?)(value ?? DimensionMm) : null;
            return new PdfPoleSewSettings {
                TopMm = Offset(PoleTopEnabled(), PoleTopMm),
                BottomMm = Offset(PoleBottomEnabled(), PoleBottomMm),
                LeftMm = Offset(PoleSidesEnabled(), PoleLeftMm),
                RightMm = Offset(PoleSidesEnabled(), PoleRightMm),
                LineThicknessMm = (double)(.06m * sourceScale),
                LineColor = PoleLineColor ?? "#000000",
                SlitColor = TypeCode == "ROUND" && MakeSlit ? PoleSlitColor ?? PoleLineColor ?? "#000000" : null,
                MakeDesignLine = MakeDesignLine
            };
        }
        public decimal ScrollTopMm { get; set; } = 5m;
        public decimal ScrollBottomMm { get; set; } = 5m;
        public decimal LineWidthMm { get; set; } = .18m;
        // PET: inset from the existing output page; null preserves legacy banner geometry.
        public decimal? CutInsetTopMm { get; set; }
        public decimal? CutInsetBottomMm { get; set; }
        public decimal? CutInsetLeftMm { get; set; }
        public decimal? CutInsetRightMm { get; set; }
        public bool ShowImageBorder { get; set; }
        public bool HasImageCutline()
        {
            return ShowImageBorder || (CutInsetTopMm ?? 0m) != 0m || (CutInsetBottomMm ?? 0m) != 0m
                || (CutInsetLeftMm ?? 0m) != 0m || (CutInsetRightMm ?? 0m) != 0m;
        }
        public bool HasCutInsets()
        {
            return CutInsetTopMm.HasValue || CutInsetBottomMm.HasValue || CutInsetLeftMm.HasValue || CutInsetRightMm.HasValue;
        }
        public string ColorMode { get; set; } = "SPOT";
        public string SpotColorName { get; set; } = "thru";
        public bool FromSource { get; set; }
        public string HoleBackgroundColor { get; set; } = "#FFFFFF";
        public string HoleMarkerColor { get; set; } = "#000000";
        public string HoleMarkKind { get; set; } = "DOT";
        public decimal MarkLeftRightMm { get; set; } = 20;
        public decimal MarkTopBottomMm { get; set; } = 20;
        public HoleMarkEdges HoleEdges { get; set; }
        // Null represents the single placement used by older orders.
        public List<HoleMarkPlacement> HolePlacements { get; set; }
        public IEnumerable<HoleMarkPlacement> GetHolePlacements()
        {
            if (HolePlacements != null) return HolePlacements;
            return new[] { new HoleMarkPlacement { TypeCode = TypeCode, Edges = GetHoleEdges(), SpacingMm = (double)HoleSpacingMm } };
        }
        public HoleMarkEdges GetHoleEdges()
        {
            return HoleEdges ?? HoleMarkEdges.FromSymmetric((double)MarkLeftRightMm, (double)MarkTopBottomMm);
        }
        public decimal HoleSpacingMm { get; set; } = 500;
    }
}
