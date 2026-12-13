from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from pypdf import PdfReader, PdfWriter
from pypdf.generic import ContentStream, DecodedStreamObject, NameObject

spec = spec_from_file_location("worker", Path(__file__).resolve().parents[1] / "PdfWorker/pdf_worker.py")
worker = module_from_spec(spec)
spec.loader.exec_module(worker)


class LoopSewTests(unittest.TestCase):
    def test_layout_size_and_colors_at_both_rip_scales(self):
        with TemporaryDirectory() as folder:
            source, output = Path(folder) / "source.pdf", Path(folder) / "output.pdf"
            writer = PdfWriter()
            page = writer.add_blank_page(width=180 * worker.MM, height=120 * worker.MM)
            stream = DecodedStreamObject()
            stream.set_data(f"1 0 0 rg 0 0 {180 * worker.MM} {120 * worker.MM} re f".encode())
            page[NameObject("/Contents")] = writer._add_object(stream)
            writer.write(source)

            # The source sits inside asymmetric page margins, with extra whitespace
            # above and below from CONTAIN. All guides must follow the visible source.
            left, bottom, right, top = 3, 12, 183, 132
            corners = {(left, bottom), (left, top), (right, bottom), (right, top)}
            edges = {(93, bottom), (93, top), (left, 72), (right, 72)}
            for scale in (1, 10):
                for layout, expected in (("CORNERS", corners), ("EDGE_MIDPOINTS", edges),
                                         ("BOTH", corners | edges)):
                    with self.subTest(scale=scale, layout=layout):
                        settings = dict(TargetWidthMm=180, TargetHeightMm=140,
                                        MakeCutline=False, MakeHole=False,
                                        EdgeLeftMm=3, EdgeRightMm=5, EdgeBottomMm=2, EdgeTopMm=4,
                                        OutputRipScale=scale,
                                        LoopSew=dict(TypeCode=layout, OuterColor="#00FFFF", InnerColor="#FF00FF"))
                        result = worker.execute(dict(Operation="generate", SourcePath=str(source),
                                                     OutputPath=str(output), Settings=settings))
                        self.assertAlmostEqual(result["OutputWidthMm"], 188 / scale)
                        self.assertAlmostEqual(result["OutputHeightMm"], 146 / scale)
                        reader = PdfReader(output)
                        operations = ContentStream(reader.pages[0].get_contents(), reader).operations
                        markers = set()
                        for index, (color, op) in enumerate(operations):
                            if op != b"k" or list(color) != [1, 0, 0, 0]:
                                continue
                            matrix, matrix_op = operations[index - 1]
                            self.assertEqual(matrix_op, b"cm")
                            _, _, dx, dy, x, y = map(float, matrix)
                            # Diagonal guides start half a marker width in from each corner.
                            is_corner = abs(dx * dy) > 0
                            if is_corner:
                                self.assertAlmostEqual(abs(dx), 2 ** -.5)
                                self.assertAlmostEqual(abs(dy), 2 ** -.5)
                                x -= dx * .25 * worker.MM
                                y -= dy * .25 * worker.MM
                            anchor = (round(x / worker.MM, 5), round(y / worker.MM, 5))
                            self.assertNotIn(anchor, markers)
                            markers.add(anchor)
                            self.assertGreater(dx * (93 - anchor[0]) + dy * (72 - anchor[1]), 0)
                            self.assertEqual(operations[index + 3], ([0, 1, 0, 0], b"k"))
                            for offset, size in ((1, (.5, .8)), (4, (.3, .6))):
                                rect, rect_op = operations[index + offset]
                                self.assertEqual(rect_op, b"re")
                                self.assertEqual(operations[index + offset + 1][1], b"f")
                                for value, expected_size in zip(rect[2:], size):
                                    self.assertAlmostEqual(float(value) / worker.MM / scale,
                                                           expected_size / scale)
                        self.assertEqual(markers, expected)
                        if scale != 1:
                            self.assertEqual(operations[1], ([.1, 0, 0, .1, 0, 0], b"cm"))

    def test_invalid_layout_and_color(self):
        for loop in ([], {"TypeCode": "UNKNOWN"}, {"TypeCode": "BOTH", "InnerColor": "black"},
                     {"TypeCode": "FOUR_CORNERS", "Placements": []},
                     {"TypeCode": "FOUR_CORNERS", "Placements": [
                         {"TypeCode": "FOUR_CORNERS", "Edges": {
                             "LeftEnabled": False, "RightEnabled": False,
                             "TopEnabled": False, "BottomEnabled": False}}]}):
            with self.subTest(loop=loop), self.assertRaisesRegex(ValueError, "끈고리"):
                worker.generation_settings({"TargetWidthMm": 180, "TargetHeightMm": 120, "LoopSew": loop})

    def test_corner_marks_touch_image_edges_and_ignore_saved_insets(self):
        first = dict(TypeCode="FOUR_CORNERS", Edges=dict(
            TopEnabled=True, BottomEnabled=False, LeftEnabled=True, RightEnabled=False,
            LeftMm=9, RightMm=23, TopMm=13, BottomMm=19))
        second = dict(TypeCode="FOUR_CORNERS", Edges=dict(
            TopEnabled=False, BottomEnabled=True, LeftEnabled=False, RightEnabled=False,
            LeftMm=28, RightMm=34, TopMm=16, BottomMm=25))
        with TemporaryDirectory() as folder:
            source, output = Path(folder) / "source.pdf", Path(folder) / "output.pdf"
            writer = PdfWriter()
            page = writer.add_blank_page(width=180 * worker.MM, height=120 * worker.MM)
            stream = DecodedStreamObject()
            stream.set_data(f"1 0 0 rg 0 0 {180 * worker.MM} {120 * worker.MM} re f".encode())
            page[NameObject("/Contents")] = writer._add_object(stream)
            writer.write(source)

            for scale in (1, 10):
                with self.subTest(scale=scale):
                    settings = dict(TargetWidthMm=180, TargetHeightMm=140,
                                    MakeCutline=False, MakeHole=True, HolePlacements=[first],
                                    EdgeLeftMm=3, EdgeRightMm=5, EdgeBottomMm=2, EdgeTopMm=4,
                                    OutputRipScale=scale,
                                    LoopSew=dict(TypeCode="FOUR_CORNERS", Placements=[first, second],
                                                 OuterColor="#00FFFF", InnerColor="#FF00FF"))
                    result = worker.execute(dict(Operation="generate", SourcePath=str(source),
                                                 OutputPath=str(output), Settings=settings))
                    self.assertEqual(result["MarkCount"], 3)
                    self.assertIn("끈고리미싱 5개", result["Recipe"])
                    # CONTAIN puts the image inside the page margins and letterboxes it vertically.
                    expected = [(3, 12, 1, 1), (3, 132, 1, -1), (183, 132, -1, -1),
                                (3, 12, 1, 1), (183, 12, -1, 1)]
                    reader = PdfReader(output)
                    ops = ContentStream(reader.pages[0].get_contents(), reader).operations
                    markers = []
                    for index, (color, op) in enumerate(ops):
                        if op != b"k" or list(color) != [1, 0, 0, 0]:
                            continue
                        matrix, matrix_op = ops[index-1]
                        self.assertEqual(matrix_op, b"cm")
                        _, _, dx, dy, x, y = map(float, matrix)
                        rect, rect_op = ops[index+1]
                        self.assertEqual(rect_op, b"re")
                        self.assertAlmostEqual(float(rect[2]) / worker.MM / scale, .5 / scale)
                        length = float(rect[3]) / worker.MM
                        self.assertAlmostEqual(length / scale, .8 / scale)
                        self.assertEqual(ops[index+3], ([0, 1, 0, 0], b"k"))
                        markers.append((round(x / worker.MM - dx * .25, 5),
                                        round(y / worker.MM - dy * .25, 5),
                                        round(dx * 2**.5), round(dy * 2**.5)))
                    self.assertEqual(markers, expected)
                    normalized = worker.generation_settings(settings)
                    self.assertEqual(worker.mark_positions(normalized), [(12, 21), (12, 129), (160, 129)])
                    for row in normalized["LoopSew"]["Placements"]:
                        for side in ("Left", "Right", "Top", "Bottom"):
                            self.assertEqual(row["Edges"][side + "Mm"], 0)

    def test_horizontal_runs_use_visible_image_width_and_both_endpoints(self):
        with TemporaryDirectory() as folder:
            source, output = Path(folder) / "source.pdf", Path(folder) / "output.pdf"
            writer = PdfWriter()
            page = writer.add_blank_page(width=180 * worker.MM, height=120 * worker.MM)
            stream = DecodedStreamObject()
            stream.set_data(f"1 0 0 rg 0 0 {180 * worker.MM} {120 * worker.MM} re f".encode())
            page[NameObject("/Contents")] = writer._add_object(stream)
            writer.write(source)

            top = {"Mode": "UNIFORM", "Count": 5, "StartLeftMm": 20, "EndRightMm": 30}
            for scale in (1, 10):
                for gap, bottom_x in ((50, [13, 73, 133, 193]), (95, [13, 193]), (500, [13, 193])):
                    with self.subTest(scale=scale, gap=gap):
                        run = dict(TypeCode="CUSTOM_SPACING", TopRun=top, BottomRun=dict(Mode="FIXED", SpacingMm=gap))
                        settings = dict(TargetWidthMm=200, TargetHeightMm=120, MakeCutline=False, MakeHole=False,
                                        EdgeLeftMm=3, EdgeRightMm=5, EdgeBottomMm=2, EdgeTopMm=4, OutputRipScale=scale,
                                        LoopSew=dict(TypeCode="FOUR_CORNERS", Placements=[run], OuterColor="#00FFFF"))
                        result = worker.execute(dict(Operation="generate", SourcePath=str(source),
                                                     OutputPath=str(output), Settings=settings))
                        self.assertEqual(result["MarkCount"], 0)
                        self.assertIn(f"끈고리미싱 {5 + len(bottom_x)}개", result["Recipe"])
                        reader = PdfReader(output)
                        ops = ContentStream(reader.pages[0].get_contents(), reader).operations
                        anchors = []
                        for index, (color, op) in enumerate(ops):
                            if op != b"k" or list(color) != [1, 0, 0, 0]:
                                continue
                            matrix, matrix_op = ops[index-1]
                            self.assertEqual(matrix_op, b"cm")
                            _, _, dx, dy, x, y = map(float, matrix)
                            inset = .25 if dx else 0
                            anchors.append((round(x / worker.MM - dx * inset, 5),
                                            round(y / worker.MM - dy * inset, 5), round(dx * 2**.5)))
                        expected = [(x, 122, sign) for x, sign in zip([13, 58, 103, 148, 193], [1, 0, 0, 0, -1])]
                        expected += [(x, 2, sign) for x, sign in zip(bottom_x, [1] + [0]*(len(bottom_x)-2) + [-1])]
                        self.assertEqual(anchors, expected)

    def test_vertical_runs_use_visible_image_height_and_both_endpoints(self):
        with TemporaryDirectory() as folder:
            source, output = Path(folder) / "source.pdf", Path(folder) / "output.pdf"
            writer = PdfWriter()
            page = writer.add_blank_page(width=180 * worker.MM, height=120 * worker.MM)
            stream = DecodedStreamObject()
            stream.set_data(f"1 0 0 rg 0 0 {180 * worker.MM} {120 * worker.MM} re f".encode())
            page[NameObject("/Contents")] = writer._add_object(stream)
            writer.write(source)

            left = {"Mode": "UNIFORM", "Count": 5, "StartTopMm": 20, "EndBottomMm": 30}
            for scale in (1, 10):
                for gap, right_y in ((40, [132, 92, 52, 12]), (65, [132, 12]), (500, [132, 12])):
                    with self.subTest(scale=scale, gap=gap):
                        vertical = dict(TypeCode="CUSTOM_SPACING", LeftRun=left, RightRun=dict(Mode="FIXED", SpacingMm=gap))
                        horizontal = dict(TypeCode="CUSTOM_SPACING", TopRun=dict(Mode="UNIFORM", Count=3))
                        settings = dict(TargetWidthMm=180, TargetHeightMm=140, MakeCutline=False, MakeHole=False,
                                        EdgeLeftMm=3, EdgeRightMm=5, EdgeBottomMm=2, EdgeTopMm=4, OutputRipScale=scale,
                                        LoopSew=dict(TypeCode="FOUR_CORNERS", Placements=[vertical, horizontal], OuterColor="#00FFFF"))
                        result = worker.execute(dict(Operation="generate", SourcePath=str(source),
                                                     OutputPath=str(output), Settings=settings))
                        self.assertEqual(result["MarkCount"], 0)
                        self.assertIn(f"끈고리미싱 {8 + len(right_y)}개", result["Recipe"])
                        reader = PdfReader(output)
                        ops = ContentStream(reader.pages[0].get_contents(), reader).operations
                        anchors = []
                        for index, (color, op) in enumerate(ops):
                            if op != b"k" or list(color) != [1, 0, 0, 0]:
                                continue
                            matrix, matrix_op = ops[index-1]
                            self.assertEqual(matrix_op, b"cm")
                            _, _, dx, dy, x, y = map(float, matrix)
                            inset = .25 if dx and dy else 0
                            anchors.append((round(x / worker.MM - dx * inset, 5),
                                            round(y / worker.MM - dy * inset, 5),
                                            round(dx * 2**.5), round(dy * 2**.5)))
                        expected = [(3, y, 1, sign) for y, sign in zip([132, 102, 72, 42, 12], [-1, 0, 0, 0, 1])]
                        expected += [(183, y, -1, sign) for y, sign in zip(right_y, [-1] + [0]*(len(right_y)-2) + [1])]
                        expected += [(3, 132, 1, -1), (93, 132, 0, -1), (183, 132, -1, -1)]
                        self.assertEqual(anchors, expected)

    def test_custom_runs_validate_mode_and_supported_edges(self):
        uniform = {"Mode": "UNIFORM", "Count": 4}
        for values in ({}, {"TopRun": uniform, "LeftRun": uniform},
                       {"TopRun": {"Mode": "UNIFORM", "Count": 1}},
                       {"RightRun": {"Mode": "FIXED", "SpacingMm": 0}}):
            with self.subTest(values=values), self.assertRaisesRegex(ValueError, "끈고리"):
                worker.generation_settings(dict(TargetWidthMm=180, TargetHeightMm=120, LoopSew=dict(
                    TypeCode="FOUR_CORNERS", Placements=[dict(TypeCode="CUSTOM_SPACING", **values)])))


if __name__ == "__main__":
    unittest.main(verbosity=2)
