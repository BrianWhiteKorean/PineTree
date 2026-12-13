from pathlib import Path
root=Path('PineTree/UserControlsOrder')
for name in ('UcOrder수성_그룹A','UcOrder수성_그룹B','UcOrder라텍스_그룹A'):
    p=root/(name+'.cs'); s=p.read_text(encoding='utf-8-sig')
    def replace(old,new,count=None):
        global s
        assert old in s,(name,old)
        s=s.replace(old,new) if count is None else s.replace(old,new,count)
    s=s.replace('            cbResizeTarget.SelectedIndex = 0;\n','')
    replace('            cbZoomType.SelectedIndexChanged += ZoomInputChanged;', '''            cbZoomType.SelectedIndexChanged += ZoomInputChanged;
            cbResizeTarget.DropDownStyle = InputComboBoxStyle.DropDownList;
            cbResizeTarget.SelectedIndex = 0;
            cbResizeTarget.SelectedIndexChanged += PdfInputChanged;
            cbResizeTarget.ToolTipText = "여백: 이미지 크기를 유지하고 흰 여백을 추가합니다. 이미지: 지정한 확장량만큼 이미지 전체를 늘립니다.";''')
    replace('                FitMode = "CONTAIN",','                FitMode = "CONTAIN", ResizeTarget = ResizeImage ? "IMAGE" : "PAGE",',1)
    replace('                ExpandImage = true,','                ExpandImage = true, StretchImageToTarget = ResizeImage,')
    for edge in ('Top','Bottom','Left','Right'):
        replace('Edge%sMm = PdfNumber(tbEdge%s, 0)'%(edge,edge),'Edge%sMm = ResizeImage ? 0 : PdfNumber(tbEdge%s, 0)'%(edge,edge))
    replace('        private decimal PdfImageWidthMm => UseSourceDimensionsForPdf ? PdfSourceDimensionMm(_sourceWidthMm) : WidthMm;', '''        private bool ResizeImage => cbResizeTarget.SelectedIndex == 1;

        private decimal PdfImageWidthMm => (UseSourceDimensionsForPdf ? PdfSourceDimensionMm(_sourceWidthMm) : WidthMm)
            + (ResizeImage ? (decimal)(PdfNumber(tbEdgeLeft, 0) + PdfNumber(tbEdgeRight, 0)) : 0m);''')
    replace('        private decimal PdfImageHeightMm => UseSourceDimensionsForPdf ? PdfSourceDimensionMm(_sourceHeightMm) : HeightMm;', '''        private decimal PdfImageHeightMm => (UseSourceDimensionsForPdf ? PdfSourceDimensionMm(_sourceHeightMm) : HeightMm)
            + (ResizeImage ? (decimal)(PdfNumber(tbEdgeTop, 0) + PdfNumber(tbEdgeBottom, 0)) : 0m);''')
    replace('finishedWidth + PdfNumber(tbEdgeLeft, 0) + PdfNumber(tbEdgeRight, 0)','finishedWidth + (ResizeImage ? 0 : PdfNumber(tbEdgeLeft, 0) + PdfNumber(tbEdgeRight, 0))')
    replace('finishedHeight + PdfNumber(tbEdgeTop, 0) + PdfNumber(tbEdgeBottom, 0)','finishedHeight + (ResizeImage ? 0 : PdfNumber(tbEdgeTop, 0) + PdfNumber(tbEdgeBottom, 0))')
    replace('chkAll.Enabled = tbEdgeAll.Enabled = !busy && pageReady;','chkAll.Enabled = tbEdgeAll.Enabled = cbResizeTarget.Enabled = !busy && pageReady;')
    replace('                decimal ripScale = ReadZoomRate();','                _pdfSummary += ResizeImage ? " · 확장대상: 이미지(전체 늘림)" : " · 확장대상: 여백(흰 여백)";\n                decimal ripScale = ReadZoomRate();')
    replace('                cbZoomType.SelectedIndex = state.GetZoomSelectionIndex();', '                cbZoomType.SelectedIndex = state.GetZoomSelectionIndex();\n                cbResizeTarget.SelectedIndex = state.ResizeTarget == "IMAGE" ? 1 : 0;')
    replace('완성 출력물 기준 여백(mm)','완성 출력물 기준 확장량(mm)')
    replace('완성 출력물에 추가할 흰 여백(mm)입니다.','완성 출력물에 적용할 확장량(mm)입니다. 여백 선택 시 흰 여백을 추가하고 이미지 선택 시 이미지 전체를 늘립니다.')
    p.write_text(s,encoding='utf-8-sig',newline='\r\n')
    print('Updated',name)