"""Meaningful geometry/render checks for the direct order-file controls."""
from contextlib import closing
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
from PIL import Image
from pypdf import PdfReader, PdfWriter
from pypdf.generic import ContentStream, DecodedStreamObject, NameObject
import pypdfium2 as pdfium

PROJECT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('worker', PROJECT/'PdfWorker/pdf_worker.py')
worker = importlib.util.module_from_spec(spec)
spec.loader.exec_module(worker)


class SettingsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.folder = Path(self.temp.name)
        self.source = self.folder/'wide.pdf'
        writer = PdfWriter()
        page = writer.add_blank_page(width=200*worker.MM, height=100*worker.MM)
        stream = DecodedStreamObject()
        stream.set_data(f'1 0 0 rg 0 0 {200*worker.MM} {100*worker.MM} re f'.encode('ascii'))
        page[NameObject('/Contents')] = writer._add_object(stream)
        writer.write(self.source)

    def tearDown(self):
        self.temp.cleanup()

    def generate(self, settings):
        output = self.folder/'output.pdf'
        result = worker.execute({'Operation':'generate','SourcePath':str(self.source),
                                 'OutputPath':str(output),'Settings':settings})
        return result, PdfReader(output), output

    def settings(self, **changes):
        return dict(TargetWidthMm=100, TargetHeightMm=100, EdgeLeftMm=0, EdgeRightMm=0,
                    EdgeTopMm=0, EdgeBottomMm=0, MakeCutline=False, MakeHole=False, **changes)

    def test_hidden_offset_cut_preserves_geometry_and_optional_image_border(self):
        for scale in (1, 10):
            for border in (False, True):
                settings = self.settings()
                settings.update(TargetHeightMm=50, MakeCutline=True, CutlineFromImage=True,
                                ShowImageBorder=border, CutlineColorMode='BLACK', LineWidthMm=.6,
                                CutInsetTopMm=5, CutInsetBottomMm=5, CutInsetLeftMm=5,
                                CutInsetRightMm=5, OutputRipScale=scale)
                _, visible, _ = self.generate(settings)
                original = visible.pages[0]
                _, hidden, _ = self.generate({**settings, 'DrawOffsetCutline': False})
                page = hidden.pages[0]
                self.assertEqual(list(original.mediabox), list(page.mediabox))
                self.assertEqual(list(original.trimbox), list(page.trimbox))
                ops = ContentStream(page.get_contents(), hidden).operations
                strokes = [args for args, op in ops if op == b'S']
                self.assertEqual(len(strokes), int(border))
                rectangles = [args for args, op in ops if op == b're']
                # The cut rectangle must be absent; only the artwork outline may remain.
                self.assertFalse(any(abs(float(args[2])/worker.MM*scale-110)<.001
                                     and abs(float(args[3])/worker.MM*scale-60)<.001
                                     for args in rectangles))

    def test_negative_ten_design_line_has_no_image_boundary_stroke(self):
        writer = PdfWriter()
        page = writer.add_blank_page(width=1000*worker.MM, height=800*worker.MM)
        stream = DecodedStreamObject()
        stream.set_data(f'0.5 0.8 1 rg 0 0 {1000*worker.MM} {800*worker.MM} re f'.encode('ascii'))
        page[NameObject('/Contents')] = writer._add_object(stream)
        writer.write(self.source)
        for scale in (1, 10):
            settings = self.settings()
            settings.update(TargetWidthMm=1000, TargetHeightMm=800, MakeCutline=True,
                            CutlineFromImage=True, DrawOffsetCutline=True, ShowImageBorder=False,
                            LineWidthMm=.6, CutInsetTopMm=-10, CutInsetBottomMm=-10,
                            CutInsetLeftMm=-10, CutInsetRightMm=-10, OutputRipScale=scale)
            _, reader, _ = self.generate(settings)
            page = reader.pages[0]
            self.assertAlmostEqual(float(page.mediabox.width)/worker.MM*scale, 1000, places=5)
            self.assertAlmostEqual(float(page.mediabox.height)/worker.MM*scale, 800, places=5)
            ops = ContentStream(page.get_contents(), reader).operations
            strokes = []
            for index, (args, op) in enumerate(ops):
                if op == b'S':
                    self.assertEqual(ops[index-1][1], b're')
                    # RIP reduction is carried by an enclosing transformation matrix.
                    strokes.append([float(v)/worker.MM for v in ops[index-1][0]])
            self.assertEqual(len(strokes), 1)
            for value, expected in zip(strokes[0], (10, 10, 980, 780)):
                self.assertAlmostEqual(value, expected, places=4)

    def test_hole_colors_for_dot_and_cross(self):
        for kind in ('DOT', 'CROSS'):
            with self.subTest(kind=kind):
                s = self.settings()
                s.update(MakeHole=True, HoleMarkKind=kind, MarkLeftRightMm=20, MarkTopBottomMm=20,
                         HoleBackgroundColor='#00FF00', HoleMarkerColor='#0000FF')
                _, reader, path = self.generate(s)
                snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
                self.assertEqual(snapshot['settings']['HoleBackgroundColor'], '#00FF00')
                with pdfium.PdfDocument(path) as doc:
                    page = doc[0]; bitmap = page.render(scale=10)
                    image = bitmap.to_pil().convert('RGB')
                    x, y = round(20*worker.MM*10), round(80*worker.MM*10)
                    center = image.getpixel((x, y))
                    halo = image.getpixel((x+25, y) if kind == 'DOT' else (x+12, y+12))
                    self.assertGreater(center[2], 120); self.assertGreater(center[2]-center[0], 70)
                    self.assertGreater(halo[1], 120); self.assertGreater(halo[1]-halo[2], 60)
                    image.close(); bitmap.close(); page.close()
        for color in ('red', '#GG0000', '#FFFF', 12):
            s = self.settings(); s.update(MakeHole=True, HoleBackgroundColor=color)
            with self.assertRaises(ValueError): self.generate(s)

    def test_banner_cut_insets_and_thickness_in_output_mm(self):
        for width, height in ((100, 80), (1000, 800)):
            with self.subTest(width=width):
                s = self.settings()
                s.update(TargetWidthMm=width, TargetHeightMm=height, MakeCutline=True,
                         LineWidthMm=.25, CutInsetsFromPage=True, ExpandImage=True,
                         EdgeLeftMm=2, EdgeRightMm=4, EdgeTopMm=6, EdgeBottomMm=8,
                         CutInsetTopMm=3, CutInsetBottomMm=5, CutInsetLeftMm=7, CutInsetRightMm=11)
                _, reader, _ = self.generate(s)
                page = reader.pages[0]
                self.assertAlmostEqual(float(page.mediabox.width)/worker.MM, width+6, places=5)
                self.assertAlmostEqual(float(page.mediabox.height)/worker.MM, height+14, places=5)
                ops = ContentStream(page.get_contents(), reader).operations
                rect = [list(map(float, args)) for args, op in ops if op == b're'][-1]
                for actual, expected in zip(rect, (7, 5, width+6-18, height+14-8)):
                    self.assertAlmostEqual(actual/worker.MM, expected, places=5)
                stroke = [float(args[0])/worker.MM for args, op in ops if op == b'w'][-1]
                self.assertAlmostEqual(stroke, .25, places=7)
                s['CutInsetLeftMm'] = width+6
                with self.assertRaises(ValueError): self.generate(s)

    def test_directional_cutlines_stroke_only_nonzero_sides(self):
        cases = (
            ({}, ()),
            ({'Top': 3}, ((0, 77, 100, 77),)),
            ({'Bottom': 5}, ((0, 5, 100, 5),)),
            ({'Left': 7}, ((7, 0, 7, 80),)),
            ({'Right': 11}, ((89, 0, 89, 80),)),
            ({'Top': 3, 'Bottom': 5}, ((0, 77, 100, 77), (0, 5, 100, 5))),
            ({'Top': 3, 'Bottom': 5, 'Left': 7, 'Right': 11},
             ((7, 77, 89, 77), (7, 5, 89, 5), (7, 5, 7, 77), (89, 5, 89, 77))),
        )
        for rip_scale in (1, 10):
            for insets, expected in cases:
                with self.subTest(rip_scale=rip_scale, insets=insets):
                    settings = self.settings()
                    settings.update(TargetHeightMm=80, MakeCutline=True, CutlineBySide=True,
                                    CutInsetsFromPage=True, OutputRipScale=rip_scale)
                    settings.update({f'CutInset{side}Mm': value for side, value in insets.items()})
                    result, reader, _ = self.generate(settings)
                    page = reader.pages[0]
                    ops = ContentStream(page.get_contents(), reader).operations
                    strokes = [index for index, (_, op) in enumerate(ops) if op == b'S']
                    self.assertEqual(len(strokes), len(expected))
                    for index, points in zip(strokes, expected):
                        start, end = ops[index-2:index]
                        self.assertEqual((start[1], end[1]), (b'm', b'l'))
                        for actual, mm in zip(start[0]+end[0], points):
                            self.assertAlmostEqual(float(actual)/worker.MM, mm, places=5)
                    self.assertEqual(worker.has_thru(page['/Resources']), bool(insets))
                    self.assertAlmostEqual(result['OutputWidthMm'], 100/rip_scale)
                    self.assertAlmostEqual(result['OutputHeightMm'], 80/rip_scale)

    def test_negative_cut_insets_move_inside_image_without_resizing_pdf(self):
        for rip_scale in (1, 10):
            with self.subTest(rip_scale=rip_scale):
                settings = self.settings()
                settings.update(TargetWidthMm=200, TargetHeightMm=100, OutputRipScale=rip_scale,
                                MakeCutline=True, LineWidthMm=.2, CutInsetsFromPage=True,
                                EdgeLeftMm=4, EdgeRightMm=6, EdgeTopMm=5,
                                CutInsetLeftMm=-2, CutInsetBottomMm=-3, CutInsetTopMm=-8, CutInsetRightMm=-2)
                result, reader, _ = self.generate(settings)
                page = reader.pages[0]
                for box, expected in ((page.trimbox, (6, 3, 202, 92)),
                                      (page.mediabox, (0, 0, 210, 105)),
                                      (page.cropbox, (0, 0, 210, 105))):
                    for actual, mm in zip(box, expected):
                        self.assertAlmostEqual(float(actual)/worker.MM, mm/rip_scale, places=5)
                self.assertAlmostEqual(result['OutputHeightMm'], 105/rip_scale, places=5)
                self.assertAlmostEqual(result['OutputWidthMm'], 210/rip_scale, places=5)

    def test_negative_cut_insets_follow_visible_image_inside_letterbox(self):
        settings = self.settings()
        settings.update(MakeCutline=True, CutInsetsFromPage=True,
                        CutInsetTopMm=-3, CutInsetBottomMm=-4, CutlineBySide=True)
        _, reader, _ = self.generate(settings)
        page = reader.pages[0]
        self.assertAlmostEqual(float(page.trimbox.bottom)/worker.MM, 29, places=5)
        self.assertAlmostEqual(float(page.trimbox.top)/worker.MM, 72, places=5)
        self.assertAlmostEqual(float(page.mediabox.height)/worker.MM, 100, places=5)
        ops = ContentStream(page.get_contents(), reader).operations
        self.assertEqual(sum(op == b'S' for _, op in ops), 2)
        settings.update(CutInsetBottomMm=80)
        with self.assertRaisesRegex(ValueError, '0보다'):
            self.generate(settings)

    def test_black_cutline_uses_process_black_at_both_delivery_scales(self):
        for rip_scale in (1, 10):
            with self.subTest(rip_scale=rip_scale):
                settings = self.settings()
                settings.update(MakeCutline=True, CutlineColorMode='BLACK', SpotColorName='IgnoredCut',
                                OutputRipScale=rip_scale, LineWidthMm=.25,
                                CutInsetsFromPage=True, CutlineBySide=True, CutInsetLeftMm=7)
                _, reader, _ = self.generate(settings)
                page = reader.pages[0]
                self.assertFalse(worker.has_thru(page['/Resources'], spot_name='IgnoredCut'))
                self.assertFalse(worker.has_thru(page['/Resources']))
                self.assertAlmostEqual(float(page.trimbox.left)/worker.MM, 7/rip_scale, places=5)
                ops = ContentStream(page.get_contents(), reader).operations
                stroke_index = max(index for index, (_, op) in enumerate(ops) if op == b'S')
                self.assertEqual(ops[stroke_index-4], ([0, 0, 0, 1], b'K'))
                width = float(ops[stroke_index-3][0][0])/worker.MM
                factor = next(float(args[0]) for args, op in ops if op == b'cm') if rip_scale == 10 else 1
                self.assertAlmostEqual(width*factor, .25/rip_scale, places=7)

    def test_image_cutline_uses_visible_artwork_and_expands_only_short_sides(self):
        for rip_scale in (1, 10):
            with self.subTest(rip_scale=rip_scale):
                settings = self.settings()
                settings.update(MakeCutline=True, CutlineFromImage=True, CutlineColorMode='BLACK',
                                OutputRipScale=rip_scale, LineWidthMm=.6, ExpandImage=True,
                                EdgeLeftMm=5, EdgeRightMm=20, EdgeBottomMm=4, EdgeTopMm=4,
                                CutInsetLeftMm=15, CutInsetRightMm=15, CutInsetBottomMm=35, CutInsetTopMm=-3)
                result, reader, path = self.generate(settings)
                page = reader.pages[0]
                for box, expected in ((page.mediabox, (0, 0, 135.3, 114.3)),
                                      (page.cropbox, (0, 0, 135.3, 114.3)),
                                      (page.bleedbox, (0, 0, 135.3, 114.3)),
                                      (page.trimbox, (.3, .3, 130.3, 82.3))):
                    for actual, mm in zip(box, expected):
                        self.assertAlmostEqual(float(actual)/worker.MM, mm/rip_scale, places=5)
                self.assertAlmostEqual(result['OutputWidthMm'], 135.3/rip_scale, places=5)
                self.assertAlmostEqual(result['OutputHeightMm'], 114.3/rip_scale, places=5)
                ops = ContentStream(page.get_contents(), reader).operations
                cut_index = max(i for i, (_, op) in enumerate(ops) if op == b'S')
                self.assertEqual([op for _, op in ops[cut_index-2:cut_index]], [b'w', b're'])
                stroke = float(ops[cut_index-2][0][0])/worker.MM
                pdf_scale = float(next(args[0] for args, op in ops if op == b'cm'))
                self.assertAlmostEqual(stroke*pdf_scale, .6/rip_scale, places=7)
                with pdfium.PdfDocument(path) as doc:
                    with closing(doc[0]) as rendered:
                        with closing(rendered.render(scale=3*rip_scale)) as bitmap:
                            with bitmap.to_pil().convert('RGB') as image:
                                def pixel(x, y):
                                    return image.getpixel((round(x*worker.MM*3), round((114.3-y)*worker.MM*3)))
                                self.assertLess(max(pixel(.3, 50)), 50)
                                self.assertEqual(pixel(8, 50), (255, 255, 255))
                                self.assertEqual(pixel(20, 50), (255, 0, 0))

    def test_image_border_checkbox_is_independent_of_zero_and_nonzero_offsets(self):
        settings = self.settings()
        settings.update(TargetHeightMm=50, MakeCutline=True, CutlineFromImage=True,
                        CutlineBySide=True, LineWidthMm=.6)
        for show_border in (False, True):
            for top_offset in (0, 5):
                with self.subTest(show_border=show_border, top_offset=top_offset):
                    result, reader, _ = self.generate({**settings, 'ShowImageBorder': show_border,
                                                       'CutInsetTopMm': top_offset})
                    page = reader.pages[0]
                    ops = ContentStream(page.get_contents(), reader).operations
                    strokes = [op for _, op in ops if op == b'S']
                    self.assertEqual(len(strokes), int(show_border) + int(top_offset != 0))
                    self.assertEqual(worker.has_thru(page['/Resources']), bool(show_border or top_offset))
                    self.assertAlmostEqual(result['OutputWidthMm'], 100.6 if show_border else 100, places=5)
                    bottom_padding = .3 if show_border else 0
                    top_padding = .3 if show_border or top_offset else 0
                    expected_height = 50 + top_offset + bottom_padding + top_padding
                    self.assertAlmostEqual(result['OutputHeightMm'], expected_height, places=5)
                    self.assertAlmostEqual(float(page.trimbox.height)/worker.MM, 50 + top_offset, places=5)
                    if top_offset:
                        line = next((ops[i-2][0], ops[i-1][0]) for i, (_, op) in enumerate(ops)
                                    if op == b'S' and ops[i-1][1] == b'l')
                        for actual, mm in zip((*line[0], *line[1]), (0, 55, 100, 55)):
                            self.assertAlmostEqual(float(actual)/worker.MM, mm, places=5)
                    if show_border:
                        outline = next(ops[i-1][0] for i, (_, op) in enumerate(ops) if op == b'S' and ops[i-1][1] == b're')
                        for actual, mm in zip(outline, (0, 0, 100, 50)):
                            self.assertAlmostEqual(float(actual)/worker.MM, mm, places=5)

    def test_image_cut_sizes_validate_when_zero_sides_are_omitted(self):
        settings = self.settings()
        settings.update(TargetHeightMm=50, MakeCutline=True, CutlineFromImage=True, LineWidthMm=.6,
                        EdgeLeftMm=2, EdgeRightMm=2, EdgeTopMm=2, EdgeBottomMm=2,
                        CutInsetTopMm=-1, CutInsetBottomMm=-3)
        result, reader, _ = self.generate(settings)
        self.assertAlmostEqual(result['OutputWidthMm'], 104, places=5)
        self.assertAlmostEqual(result['OutputHeightMm'], 54, places=5)
        self.assertAlmostEqual(float(reader.pages[0].trimbox.height)/worker.MM, 46, places=5)
        with self.assertRaisesRegex(ValueError, '0보다 커야'):
            self.generate({**settings, 'CutInsetTopMm': -47})
        with self.assertRaisesRegex(ValueError, '0보다 커야'):
            self.generate({**settings, 'CutInsetLeftMm': -110, 'CutInsetRightMm': 30})
        oversized_cut = {**settings, 'CutInsetLeftMm': 20000}
        with self.assertRaises(worker.OversizeOutputError):
            self.generate(oversized_cut)
        result, _, _ = self.generate({**oversized_cut, 'AllowOversizeOutput': True, 'OutputRipScale': 10})
        self.assertGreater(result['OutputWidthMm'] * 10, 20000)

    def test_oversize_output_confirmation_uses_real_dimensions_before_rip_scaling(self):
        settings = {**self.settings(), 'TargetHeightMm': 20000, 'OutputRipScale': 10}
        result, _, _ = self.generate(settings)
        self.assertAlmostEqual(result['OutputHeightMm'], 2000)
        oversized = {**settings, 'EdgeBottomMm': 1}
        with self.assertRaises(worker.OversizeOutputError):
            self.generate(oversized)
        result, _, _ = self.generate({**oversized, 'AllowOversizeOutput': True})
        self.assertAlmostEqual(result['OutputHeightMm'], 2000.1)

    def test_band_sew_expands_only_short_sides_from_visible_artwork(self):
        for height, edges, expected_size, expected_origin in (
            (100, (0, 0, 0, 0), (260, 160), (30, 30)),
            (140, (10, 35, 4, 8), (265, 160), (30, 30)),
            (140, (34, 36, 10, 12), (270, 162), (34, 30)),
        ):
            for rip_scale in (1, 10):
                with self.subTest(height=height, edges=edges, rip_scale=rip_scale):
                    left, right, bottom, top = edges
                    s = self.settings()
                    s.update(TargetWidthMm=200, TargetHeightMm=height, OutputRipScale=rip_scale,
                             EdgeLeftMm=left, EdgeRightMm=right, EdgeBottomMm=bottom, EdgeTopMm=top,
                             ExpandImage=True, BandSewPasses=[dict(MarginMm=30, LineColor="#00FF00")])
                    result, reader, output = self.generate(s)
                    page = reader.pages[0]
                    for box in (page.mediabox, page.cropbox, page.bleedbox):
                        self.assertAlmostEqual(float(box.width)/worker.MM*rip_scale, expected_size[0], places=4)
                        self.assertAlmostEqual(float(box.height)/worker.MM*rip_scale, expected_size[1], places=4)
                    self.assertAlmostEqual(result["OutputWidthMm"]*rip_scale, expected_size[0], places=4)
                    self.assertAlmostEqual(result["OutputHeightMm"]*rip_scale, expected_size[1], places=4)

                    operations = ContentStream(page.get_contents(), reader).operations
                    color_index = next(i for i, (values, op) in enumerate(operations)
                                       if op == b"K" and list(values) == [1, 0, 1, 0])
                    rect, operator = operations[color_index+2]
                    self.assertEqual(operator, b"re")
                    for value, expected in zip(rect, (left-30, bottom+(height-100)/2-30, 260, 160)):
                        self.assertAlmostEqual(float(value)/worker.MM, expected, places=4)
                    # All artwork moves with the expanded origin while the trim box keeps its size.
                    self.assertAlmostEqual(float(page.trimbox.left)/worker.MM*rip_scale, expected_origin[0], places=4)
                    self.assertAlmostEqual(float(page.trimbox.bottom)/worker.MM*rip_scale+(height-100)/2,
                                           expected_origin[1], places=4)

    def test_pole_sew_draws_only_selected_edges_and_expands_the_page_as_needed(self):
        black = [0, 0, 0, 1]
        green = [1, 0, 1, 0]
        for offsets, expected_size, expected_lines, expected_colors in (
            (dict(LeftMm=25, RightMm=10), (255, 153), ((-20, 23, -20, 123), (215, 23, 215, 123)), [black, green]),
            (dict(TopMm=35, BottomMm=30), (235, 165), ((5, -7, 205, -7), (5, 158, 205, 158)), [black]),
            (dict(TopMm=30), (235, 153), ((5, 153, 205, 153),), [black]),
            (dict(BottomMm=0), (235, 153), ((5, 23, 205, 23),), [green]),
        ):
            with self.subTest(offsets=offsets):
                s = self.settings()
                s.update(TargetWidthMm=200, TargetHeightMm=140, ExpandImage=True,
                         EdgeLeftMm=5, EdgeRightMm=30, EdgeBottomMm=3, EdgeTopMm=10, OutputRipScale=10,
                         PoleSewPasses=[dict(offsets, LineColor="#00FF00")])
                result, reader, _ = self.generate(s)
                self.assertAlmostEqual(result["OutputWidthMm"]*10, expected_size[0], places=5)
                self.assertAlmostEqual(result["OutputHeightMm"]*10, expected_size[1], places=5)
                ops = ContentStream(reader.pages[0].get_contents(), reader).operations
                self.assertEqual([list(values) for values, op in ops if op == b"K"], expected_colors)
                paths = [(values, op) for values, op in ops if op in (b"m", b"l")]
                self.assertEqual([op for _, op in paths], [b"m", b"l"]*len(expected_lines))
                for index, expected in enumerate(expected_lines):
                    values = list(paths[2*index][0]) + list(paths[2*index+1][0])
                    for value, coordinate in zip(values, expected):
                        self.assertAlmostEqual(float(value)/worker.MM, coordinate, places=5)

    def test_pole_sew_slit_and_design_line_colors_and_geometry(self):
        for slit, design in ((False, True), (True, False), (True, True)):
            with self.subTest(slit=slit, design=design):
                s = self.settings()
                s.update(ExpandImage=True, PoleSewPasses=[dict(LeftMm=10, RightMm=20, LineColor="#FF00FF",
                         SlitColor="#00FF00" if slit else None, MakeDesignLine=design)])
                result, reader, _ = self.generate(s)
                self.assertAlmostEqual(result["OutputWidthMm"], 130, places=5)
                self.assertAlmostEqual(result["OutputHeightMm"], 100, places=5)
                ops = ContentStream(reader.pages[0].get_contents(), reader).operations
                colors = [(i, list(values)) for i, (values, op) in enumerate(ops) if op == b"K"]
                design_color = [0, 1, 0, 0]
                self.assertEqual([color for _, color in colors],
                                 ([design_color] if design else []) + [[1, 0, 1, 0] if slit else [0, 0, 0, 1]])
                offset_index = colors[-1][0]
                self.assertEqual([op for _, op in ops[offset_index+2:offset_index+7]],
                                 [b"m", b"l", b"m", b"l", b"S"])
                if design:
                    rect, op = ops[colors[0][0]+2]
                    self.assertEqual(op, b"re")
                    for value, expected in zip(rect, (0, 25, 100, 50)):
                        self.assertAlmostEqual(float(value)/worker.MM, expected, places=5)

    def test_image_expansion_adds_white_canvas_margins(self):
        writer = PdfWriter()
        page = writer.add_blank_page(width=1000*worker.MM, height=800*worker.MM)
        stream = DecodedStreamObject()
        stream.set_data(f'1 0 0 rg 0 0 {1000*worker.MM} {800*worker.MM} re f '
                        f'0 0 1 rg {250*worker.MM} 0 {500*worker.MM} {800*worker.MM} re f'.encode('ascii'))
        page[NameObject('/Contents')] = writer._add_object(stream)
        writer.write(self.source)
        for left, right, top, bottom in ((5, 5, 5, 5), (10, 30, 20, 40), (0, 10, 20, 0), (0, 0, 0, 0)):
            with self.subTest(edges=(left, right, top, bottom)):
                s = self.settings()
                s.update(TargetWidthMm=1000, TargetHeightMm=800, ExpandImage=True,
                         EdgeLeftMm=left, EdgeRightMm=right, EdgeTopMm=top, EdgeBottomMm=bottom)
                result, reader, path = self.generate(s)
                width, height = 1000+left+right, 800+top+bottom
                self.assertAlmostEqual(result['OutputWidthMm'], width)
                self.assertAlmostEqual(result['OutputHeightMm'], height)
                self.assertAlmostEqual(float(reader.pages[0].trimbox.left)/worker.MM, left)
                operations = ContentStream(reader.pages[0].get_contents(), reader).operations
                matrices = [list(map(float, values)) for values, op in operations if op == b'cm']
                expected_matrix = (1, 0, 0, 1, left*worker.MM, bottom*worker.MM)
                self.assertTrue(any(all(abs(a-b) < 1e-5 for a, b in zip(m, expected_matrix)) for m in matrices))
                with pdfium.PdfDocument(path) as doc:
                    page = doc[0]
                    bitmap = page.render(scale=.5, fill_color=(0, 255, 0, 255))
                    image = bitmap.to_pil().convert('RGB')
                    px_per_mm = worker.MM*.5
                    samples = [(left+x, top+400, color) for x, color in (
                        (10, (255, 0, 0)), (240, (255, 0, 0)), (260, (0, 0, 255)),
                        (740, (0, 0, 255)), (760, (255, 0, 0)), (990, (255, 0, 0)))]
                    margins = ((left, left/2, height/2), (right, width-right/2, height/2),
                               (top, width/2, top/2), (bottom, width/2, height-bottom/2))
                    samples.extend((x, y, (255, 255, 255)) for edge, x, y in margins if edge)
                    for x, y, color in samples:
                        self.assertEqual(image.getpixel((int(x*px_per_mm), int(y*px_per_mm))), color)
                    image.close(); bitmap.close(); page.close()

    def test_cutline_matches_trim_box_after_corner_bleed(self):
        writer = PdfWriter()
        page = writer.add_blank_page(width=820*worker.MM, height=59*worker.MM)
        stream = DecodedStreamObject()
        stream.set_data(f'1 0 0 rg 0 0 {820*worker.MM} {59*worker.MM} re f'.encode('ascii'))
        page[NameObject('/Contents')] = writer._add_object(stream)
        writer.write(self.source)
        for mode in ('CONTAIN', 'COVER'):
            for left, right, top, bottom in ((2, 2, 2, 2), (1, 3, 5, 7), (0, 0, 0, 0)):
                with self.subTest(mode=mode, edges=(left, right, top, bottom)):
                    settings = self.settings()
                    settings.update(TargetWidthMm=820, TargetHeightMm=59, FitMode=mode,
                        EdgeLeftMm=left, EdgeRightMm=right, EdgeTopMm=top, EdgeBottomMm=bottom,
                        MakeCutline=True, LineWidthMm=.18)
                    _, reader, _ = self.generate(settings)
                    content = ContentStream(reader.pages[0].get_contents(), reader)
                    rectangles = [values for values, operator in content.operations if operator == b're']
                    actual = [float(v)/worker.MM for v in rectangles[-1]]
                    for value, expected in zip(actual, (left, bottom, 820, 59)):
                        self.assertAlmostEqual(value, expected, places=5)

    def test_asymmetric_edges_and_optional_marks(self):
        s=self.settings();s.update(EdgeLeftMm=1,EdgeRightMm=3,EdgeTopMm=5,EdgeBottomMm=7)
        result,r,_=self.generate(s);p=r.pages[0]
        self.assertAlmostEqual(float(p.mediabox.width)/worker.MM,104,places=5)
        self.assertAlmostEqual(float(p.mediabox.height)/worker.MM,112,places=5)
        self.assertAlmostEqual(float(p.trimbox.bottom)/worker.MM,7,places=5)
        self.assertFalse(worker.has_thru(p['/Resources']))
        self.assertEqual(result['MarkCount'],0)

    def test_contain_letterbox_and_cover_crop(self):
        for mode, expected in [('CONTAIN',(255,255,255)),('COVER',(255,0,0))]:
            s=self.settings(FitMode=mode)
            result,_,output=self.generate(s)
            with pdfium.PdfDocument(str(output)) as doc:
                image=doc[0].render(scale=1).to_pil().convert('RGB')
                self.assertEqual(image.getpixel((image.width//2,10)),expected)
                self.assertEqual(image.getpixel((image.width//2,image.height//2)),(255,0,0))
            self.assertAlmostEqual(result['Scale'],.5 if mode=='CONTAIN' else 1)

    def test_spot_name_line_width_and_disabled_punch(self):
        s=self.settings();s.update(MakeCutline=True,SpotColorName='Kiss Cut#1',LineWidthMm=.35)
        _,r,output=self.generate(s);p=r.pages[0]
        self.assertTrue(worker.has_thru(p['/Resources'],spot_name='Kiss Cut#1'))
        ops=ContentStream(p.get_contents(),r).operations
        self.assertTrue(any(op==b'w' and abs(float(a[0])-.35*worker.MM)<1e-6 for a,op in ops))
        self.assertFalse(any(op==b'gs' and a[0]=='/BlackOverprint' for a,op in ops))

    def test_four_corners_positions(self):
        s=self.settings();s.update(MakeHole=True,MarkLeftRightMm=10,MarkTopBottomMm=15)
        result,r,_=self.generate(s)
        snap=json.loads(r.metadata['/PineTreeGenerationSettings'])
        self.assertEqual(result['MarkCount'],4)
        self.assertEqual(worker.mark_positions(snap['settings']),[(10,15),(10,85),(90,15),(90,85)])

    def test_custom_max_spacing_and_no_duplicate_corners(self):
        s=self.settings();s.update(MakeHole=True,HoleType='CUSTOM_SPACING',HoleSpacingMm=30,
                                  MarkLeftRightMm=10,MarkTopBottomMm=10)
        result,r,_=self.generate(s)
        positions=worker.mark_positions(worker.generation_settings(s))
        self.assertEqual(result['MarkCount'],12)
        self.assertEqual(len(set(positions)),12)
        self.assertEqual(sum(op==b'gs' and a[0]=='/BlackOverprint'
                             for a,op in ContentStream(r.pages[0].get_contents(),r).operations),12)

    def test_mark_kind_geometry_and_render(self):
        for kind, mode, expected in [('DOT','FOUR_CORNERS',4),('CROSS','FOUR_CORNERS',4),
                                      ('DOT','CUSTOM_SPACING',12),('CROSS','CUSTOM_SPACING',12)]:
            with self.subTest(kind=kind, mode=mode):
                s=self.settings()
                s.update(FitMode="COVER",MakeHole=True,HoleMarkKind=kind,HoleType=mode,HoleSpacingMm=30,
                         MarkLeftRightMm=10,MarkTopBottomMm=10)
                result,r,out=self.generate(s)
                self.assertEqual(result['MarkCount'],expected)
                snap=json.loads(r.metadata['/PineTreeGenerationSettings'])
                self.assertEqual(snap['settings']['HoleMarkKind'],kind)
                self.assertIn('십자마크' if kind=='CROSS' else '점',result['Recipe'])
                ops=ContentStream(r.pages[0].get_contents(),r).operations
                # Black paths use the same centers; cross arms are 5mm, dots have zero length.
                black=False; start=None; segments=[]
                for a,op in ops:
                    if op==b'gs':black=a[0]=='/BlackOverprint'
                    elif black and op==b'm':start=tuple(map(float,a))
                    elif black and op==b'l':segments.append((start,tuple(map(float,a))))
                    elif op==b'Q':black=False
                self.assertEqual(len(segments),expected*(2 if kind=='CROSS' else 1))
                for a,b in segments:
                    self.assertAlmostEqual(abs(a[0]-b[0])+abs(a[1]-b[1]),5*worker.MM if kind=='CROSS' else 0,places=5)
                doc=pdfium.PdfDocument(out)
                image=doc[0].render(scale=4).to_pil().convert('RGB')
                def pixel(x,y):return image.getpixel((round(x*worker.MM*4),round((100-y)*worker.MM*4)))
                self.assertTrue(all(c<40 for c in pixel(10,10)))
                if kind=='CROSS':self.assertTrue(all(c<40 for c in pixel(12,10)))
                else:self.assertEqual(pixel(12,10),(255,0,0))
                doc.close()

    def test_selected_edges_with_independent_insets(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', HoleSpacingMm=40,
                        EdgeLeftMm=2, EdgeBottomMm=3)
        edges = dict(LeftEnabled=True, RightEnabled=False, TopEnabled=True, BottomEnabled=False,
                     LeftMm=10, RightMm=15, TopMm=25, BottomMm=20)
        settings['HoleEdges'] = edges
        expected = [(12, 23), (12, 78), (87, 78)]
        for mode, positions in (('FOUR_CORNERS', expected),
                                ('CUSTOM_SPACING', expected + [(49.5, 78), (12, 50.5)])):
            with self.subTest(mode=mode):
                settings['HoleType'] = mode
                result, reader, _ = self.generate(settings)
                snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
                self.assertEqual(worker.mark_positions(snapshot['settings']), positions)
                self.assertEqual(result['MarkCount'], len(positions))
        edges.update(LeftEnabled=False, TopEnabled=False)
        result, _, _ = self.generate(settings)
        self.assertEqual(result['MarkCount'], 0)

    def test_hole_placement_rows_are_combined_and_empty_list_clears_marks(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', OutputRipScale=10)
        settings['HolePlacements'] = [
            dict(TypeCode='FOUR_CORNERS', Edges=dict(LeftMm=10, RightMm=15, TopMm=20, BottomMm=25)),
            dict(TypeCode='CUSTOM_SPACING', SpacingMm=40,
                 Edges=dict(LeftMm=15, RightMm=10, TopMm=15, BottomMm=15,
                            LeftEnabled=False, RightEnabled=False, BottomEnabled=False)),
        ]
        result, reader, _ = self.generate(settings)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        self.assertEqual(worker.mark_positions(snapshot['settings']),
                         [(10, 25), (10, 80), (85, 25), (85, 80), (15, 85), (90, 85), (52.5, 85)])
        self.assertEqual(result['MarkCount'], 7)
        self.assertEqual(result['OutputRipScale'], 10)
        settings['HolePlacements'] = []
        self.assertEqual(self.generate(settings)[0]['MarkCount'], 0)

    def test_custom_runs_use_top_left_coordinates_with_rip_scaling(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', OutputRipScale=10,
                        EdgeLeftMm=2, EdgeBottomMm=3)
        settings['HolePlacements'] = [dict(
            TypeCode='CUSTOM_SPACING',
            TopRun=dict(Mode='UNIFORM', Count=3, StartLeftMm=0, StartTopMm=10,
                        EndLeftMm=80, EndTopMm=20),
            BottomRun=dict(Mode='FIXED', Count=2, StartLeftMm=15, StartTopMm=80, SpacingMm=30),
        )]
        result, reader, _ = self.generate(settings)
        self.assertEqual(result['MarkCount'], 6)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        expected = [(2, 93), (42, 88), (82, 83), (17, 23), (52, 23), (87, 23)]
        self.assertEqual(worker.mark_positions(snapshot['settings']), expected)

        ops = ContentStream(reader.pages[0].get_contents(), reader).operations
        scale = float(next(args for args, op in ops if op == b'cm')[0])
        self.assertAlmostEqual(scale, .1)
        positions = [tuple(float(v)*scale/worker.MM for v in args)
                     for args, op in ops if op == b'm']
        self.assertEqual(len(positions), 12)
        for (x, y), (left, bottom) in zip(positions[::2], expected):
            self.assertAlmostEqual(x, left/10, places=6)
            self.assertAlmostEqual(y, bottom/10, places=6)

    def test_custom_run_validates_endpoints_and_count(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT')
        row = dict(TypeCode='CUSTOM_SPACING')
        settings['HolePlacements'] = [row]
        for run in (
            dict(Mode='UNIFORM', Count=2, StartLeftMm=5, StartTopMm=10, EndLeftMm=5, EndTopMm=10),
            dict(Mode='FIXED', Count=3, StartLeftMm=105, StartTopMm=90, SpacingMm=15),
            dict(Mode='FIXED', Count=1, StartLeftMm=10, StartTopMm=90, SpacingMm=0),
        ):
            row['BottomRun'] = run
            with self.subTest(run=run), self.assertRaises(ValueError):
                self.generate(settings)
        row['BottomRun'] = dict(Mode='UNIFORM', Count=1, StartLeftMm=5, StartTopMm=90, EndLeftMm=5, EndTopMm=90)
        self.assertEqual(self.generate(settings)[0]['MarkCount'], 1)
        row['BottomRun']['EndLeftMm'] = 15
        self.assertEqual(worker.mark_positions(worker.generation_settings(settings)), [(10, 10)])

    def test_right_inset_and_fixed_span_use_image_bounds(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', TargetWidthMm=94, MakeWood=True, WoodExtraMm=10)
        settings['HolePlacements'] = [dict(
            TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
            TopRun=dict(Mode='UNIFORM', Count=10, StartLeftMm=2, StartTopMm=2,
                        EndRightMm=2, EndTopMm=2),
            BottomRun=dict(Mode='FIXED', Count=10, StartLeftMm=12, StartTopMm=90, SpacingMm=35),
        )]
        result, reader, _ = self.generate(settings)
        self.assertEqual(result['MarkCount'], 13)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        self.assertEqual(worker.mark_positions(snapshot['settings']),
                         [(12 + step*10, 98) for step in range(10)] + [(22, 10), (57, 10), (92, 10)])

        settings['HolePlacements'][0]['BottomRun']['SpacingMm'] = 80
        result, reader, _ = self.generate(settings)
        self.assertEqual(result['MarkCount'], 11)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        self.assertEqual(worker.mark_positions(snapshot['settings'])[-1], (22, 10))

    def test_bottom_runs_measure_vertical_coordinates_from_image_bottom(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', EdgeBottomMm=3,
                        MakeWoodTopBottom=True, WoodTopBottomExtraMm=5)
        placement = dict(TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
                         BottomRun=dict(Mode='UNIFORM', Count=3, StartLeftMm=2, StartBottomMm=2,
                                        EndRightMm=2, EndBottomMm=6))
        settings['HolePlacements'] = [placement]
        result, reader, _ = self.generate(settings)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        self.assertEqual(result['MarkCount'], 3)
        self.assertEqual(worker.mark_positions(snapshot['settings']), [(2, 10), (50, 12), (98, 14)])

        placement['BottomRun'] = dict(Mode='FIXED', Count=10, StartLeftMm=40, StartBottomMm=2, SpacingMm=10)
        result, reader, _ = self.generate(settings)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        self.assertEqual(result['MarkCount'], 3)
        self.assertEqual(worker.mark_positions(snapshot['settings']), [(40, 10), (50, 10), (60, 10)])

    def test_side_runs_use_right_insets_and_fixed_span(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', OutputRipScale=10, EdgeLeftMm=3, EdgeBottomMm=5)
        placement = dict(TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
                         LeftRun=dict(Mode='UNIFORM', Count=3, StartLeftMm=2, StartTopMm=2,
                                      EndLeftMm=4, EndBottomMm=6),
                         RightRun=dict(Mode='FIXED', Count=10, StartRightMm=3, StartTopMm=20, SpacingMm=25))
        settings['HolePlacements'] = [placement]
        result, reader, _ = self.generate(settings)
        snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
        positions = [(5, 103), (6, 57), (7, 11), (100, 85), (100, 55), (100, 25)]
        self.assertEqual(result['MarkCount'], len(positions))
        self.assertEqual(worker.mark_positions(snapshot['settings']), positions)
        ops = ContentStream(reader.pages[0].get_contents(), reader).operations
        scale = float(next(args for args, op in ops if op == b'cm')[0])
        centers = [tuple(float(v)*scale/worker.MM for v in args) for args, op in ops if op == b'm']
        self.assertEqual(len(centers), len(positions)*2)
        for actual, expected in zip(centers[::2], positions):
            for coordinate, units in zip(actual, expected):
                self.assertAlmostEqual(coordinate, units/10, places=6)

        placement['RightRun'] = dict(Mode='UNIFORM', Count=3, StartRightMm=3, StartTopMm=2,
                                     EndRightMm=5, EndBottomMm=2)
        self.assertEqual(worker.mark_positions(worker.generation_settings(settings))[-3:],
                         [(100, 103), (99, 55), (98, 7)])

    def test_fixed_spacing_uses_quotient_as_interval_count_on_both_axes(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT', TargetWidthMm=1100, TargetHeightMm=1100)
        fixed = dict(Mode='FIXED', Count=0, SpacingMm=80)
        settings['HolePlacements'] = [
            dict(TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
                 TopRun=dict(fixed, StartLeftMm=20, StartTopMm=20),
                 BottomRun=dict(fixed, StartLeftMm=20, StartBottomMm=20)),
            dict(TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
                 LeftRun=dict(fixed, StartLeftMm=20, StartTopMm=20),
                 RightRun=dict(fixed, StartRightMm=20, StartTopMm=20)),
        ]
        result, reader, _ = self.generate(settings)
        axis = [20 + i*1060/13 for i in range(14)]
        positions = ([(x, y) for y in (1080, 20) for x in axis]
                     + [(x, y) for x in (20, 1080) for y in reversed(axis)])
        self.assertEqual(result['MarkCount'], len(positions))
        ops = ContentStream(reader.pages[0].get_contents(), reader).operations
        centers = [tuple(round(float(v)/worker.MM, 6) for v in args) for args, op in ops if op == b'm']
        self.assertEqual(len(centers), 2 * len(positions))
        for actual, expected in zip(centers[::2], positions):
            for coordinate, units in zip(actual, expected):
                self.assertAlmostEqual(coordinate, units, places=5)

        settings['HolePlacements'][0]['TopRun']['SpacingMm'] = .001
        with self.assertRaisesRegex(ValueError, '2,000'):
            self.generate(settings)

    def test_uniform_runs_skip_preexisting_perpendicular_endpoints_in_row_order(self):
        settings = self.settings()
        settings.update(MakeHole=True, HoleMarkKind='DOT')
        horizontal = dict(TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
                          TopRun=dict(Mode='UNIFORM', Count=2, StartLeftMm=2, StartTopMm=2, EndRightMm=2, EndTopMm=2),
                          BottomRun=dict(Mode='UNIFORM', Count=2, StartLeftMm=2, StartBottomMm=2, EndRightMm=2, EndBottomMm=2))
        vertical = dict(TypeCode='CUSTOM_SPACING', ImageCoordinates=True,
                        LeftRun=dict(Mode='UNIFORM', Count=2, StartLeftMm=2, StartTopMm=2, EndLeftMm=2, EndBottomMm=2),
                        RightRun=dict(Mode='UNIFORM', Count=2, StartRightMm=2, StartTopMm=2, EndRightMm=2, EndBottomMm=2))
        for rows, endpoints, inside in (
            ([horizontal, vertical], [(2, 98), (98, 98), (2, 2), (98, 2)], [(2, 66), (2, 34), (98, 66), (98, 34)]),
            ([vertical, horizontal], [(2, 98), (2, 2), (98, 98), (98, 2)], [(34, 98), (66, 98), (34, 2), (66, 2)]),
        ):
            with self.subTest(first=rows[0]):
                settings['HolePlacements'] = rows
                result, reader, _ = self.generate(settings)
                snapshot = json.loads(reader.metadata['/PineTreeGenerationSettings'])
                self.assertEqual(result['MarkCount'], 8)
                self.assertEqual(worker.mark_positions(snapshot['settings']), endpoints + inside)

        settings['HolePlacements'] = [horizontal, vertical]
        vertical['LeftRun']['Count'] = 1
        vertical['RightRun']['EndRightMm'] = 4
        self.assertEqual(worker.mark_positions(worker.generation_settings(settings))[-3:],
                         [(2, 50), (97, 50), (96, 2)])
        vertical['RightRun']['StartRightMm'] = 4
        self.assertEqual(worker.mark_positions(worker.generation_settings(settings))[-2:],
                         [(96, 98), (96, 2)])
        vertical['RightRun'] = dict(Mode='FIXED', Count=2, StartRightMm=2, StartTopMm=2, SpacingMm=20)
        self.assertEqual(worker.mark_positions(worker.generation_settings(settings))[-5:],
                         [(98, 98), (98, 74), (98, 50), (98, 26), (98, 2)])

    def test_dot_diameters_follow_delivery_pdf_scale(self):
        for scale, rip_scale in ((1, 1), (10, 10), (10, 1)):
            with self.subTest(scale=scale, rip_scale=rip_scale):
                writer = PdfWriter()
                size = 100*worker.MM/scale
                page = writer.add_blank_page(width=size, height=size)
                stream = DecodedStreamObject()
                stream.set_data(f'1 0 0 rg 0 0 {size} {size} re f'.encode('ascii'))
                page[NameObject('/Contents')] = writer._add_object(stream)
                writer.write(self.source)
                settings = self.settings()
                settings.update(MakeHole=True, HoleMarkKind='DOT', OutputRipScale=rip_scale,
                                MakeCutline=True, EdgeLeftMm=2, EdgeRightMm=2)
                result, reader, _ = self.generate(settings)
                self.assertAlmostEqual(result['Scale'], scale, places=5)
                self.assertEqual(result['OutputRipScale'], rip_scale)
                page = reader.pages[0]
                self.assertAlmostEqual(float(page.mediabox.width)/worker.MM, 104/rip_scale, places=5)
                self.assertAlmostEqual(float(page.trimbox.left)/worker.MM, 2/rip_scale, places=5)
                self.assertAlmostEqual(float(page.trimbox.width)/worker.MM, 100/rip_scale, places=5)
                self.assertAlmostEqual(result['OutputWidthMm'], 104/rip_scale, places=5)
                ops = ContentStream(page.get_contents(), reader).operations
                delivery_factor = 1
                if rip_scale != 1:
                    transform = next(args for args, op in ops if op == b'cm')
                    delivery_factor = float(transform[0])
                    self.assertAlmostEqual(delivery_factor, 1/rip_scale)
                    self.assertAlmostEqual(float(transform[3]), delivery_factor)
                widths = [float(args[0])/worker.MM for args, op in ops if op == b'w']
                self.assertEqual(len(widths), 9)
                for halo, center in zip(widths[:8:2], widths[1:8:2]):
                    self.assertAlmostEqual(halo*delivery_factor, 2.4/rip_scale, places=6)
                    self.assertAlmostEqual(center*delivery_factor, 1.6/rip_scale, places=6)
                self.assertAlmostEqual(widths[-1]*delivery_factor, .18/rip_scale, places=6)

    def test_invalid_input_rejected_before_output_write(self):
        for change in [dict(TargetWidthMm=0),dict(EdgeLeftMm=-1),dict(TargetWidthMm=float('nan')),dict(OutputRipScale=.1),
                       dict(MakeHole=True,HoleMarkKind='UNKNOWN'),dict(FitMode='STRETCH'),dict(MakeHole=True,MarkLeftRightMm=60),
                       dict(MakeHole=True,HoleType='CUSTOM_SPACING',HoleSpacingMm=.0001)]:
            s=self.settings();s.update(change)
            with self.assertRaises(ValueError):self.generate(s)
            self.assertFalse((self.folder/'output.pdf').exists())

    def test_pdf_ai_eps_jpg_accept_settings(self):
        jpg=self.folder/'input.jpg';Image.new('RGB',(200,100),'red').save(jpg)
        eps=self.folder/'input.eps';eps.write_text('%!PS-Adobe-3.0 EPSF-3.0\n%%BoundingBox: 0 0 200 100\n1 0 0 setrgbcolor 0 0 200 100 rectfill\nshowpage\n',encoding='ascii')
        ai=self.folder/'input.ai';ai.write_bytes(self.source.read_bytes())
        for source in (self.source,ai,eps,jpg):
            result=worker.execute({'Operation':'generate','SourcePath':str(source),
                'OutputPath':str(self.folder/(source.suffix[1:]+'-result.pdf')),'Settings':self.settings()})
            self.assertAlmostEqual(result['OutputWidthMm'],100)

    def test_ai_sample_design_regions(self):
        folder=PROJECT.parents[1]/'1.요구분석/샘플파일'
        for name, size in [('AL족자_상하여백_904X1514_1EA_별색.ai',(904,1504)),
                           ('현수막_상하원형각목_700x1000.ai',(700,1000))]:
            result=worker.execute({'Operation':'inspect','SourcePath':str(folder/name)})
            self.assertAlmostEqual(result['DesignWidthMm'],size[0],places=2)
            self.assertAlmostEqual(result['DesignHeightMm'],size[1],places=2)

if __name__=='__main__':unittest.main(verbosity=2)
