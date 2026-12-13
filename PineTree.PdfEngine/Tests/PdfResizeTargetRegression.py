from pathlib import Path
import importlib.util
import tempfile
import unittest
from pypdf import PdfReader, PdfWriter
from pypdf.generic import DecodedStreamObject, NameObject, ContentStream
import pypdfium2 as pdfium
PROJECT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('worker',PROJECT/'PdfWorker/pdf_worker.py')
worker=importlib.util.module_from_spec(spec);spec.loader.exec_module(worker)
def fixture(path):
    w=PdfWriter();p=w.add_blank_page(width=100*worker.MM,height=80*worker.MM)
    data=f'1 0 0 rg 0 0 {100*worker.MM} {80*worker.MM} re f 0 0 1 rg {40*worker.MM} {30*worker.MM} {20*worker.MM} {20*worker.MM} re f'
    stream=DecodedStreamObject();stream.set_data(data.encode());p[NameObject('/Contents')]=w._add_object(stream);w.write(path)
class ResizeTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory();self.root=Path(self.tmp.name);self.source=self.root/'source.pdf';fixture(self.source)
    def tearDown(self):self.tmp.cleanup()
    def generate(self,image,scale=1,**extra):
        s=dict(TargetWidthMm=110 if image else 100,TargetHeightMm=94 if image else 80,
               EdgeLeftMm=0 if image else 3,EdgeRightMm=0 if image else 7,
               EdgeTopMm=0 if image else 5,EdgeBottomMm=0 if image else 9,
               ExpandImage=True,StretchImageToTarget=image,MakeCutline=False,MakeHole=False,OutputRipScale=scale)
        s.update(extra);out=self.root/('image.pdf' if image else 'page.pdf')
        result=worker.execute(dict(Operation='generate',SourcePath=str(self.source),OutputPath=str(out),Settings=s))
        return result,out
    def test_white_canvas_vs_stretched_artwork_and_rip_scale(self):
        for scale in (1,10):
            for image in (False,True):
                with self.subTest(image=image,scale=scale):
                    result,out=self.generate(image,scale)
                    self.assertAlmostEqual(result['OutputWidthMm']*scale,110);self.assertAlmostEqual(result['OutputHeightMm']*scale,94)
                    page=PdfReader(out).pages[0];self.assertNotIn('/Image',str(page['/Resources']))
                    self.assertAlmostEqual(float(page.trimbox.width)/worker.MM*scale,110 if image else 100,places=5)
                    with pdfium.PdfDocument(out) as doc:
                        p=doc[0];bmp=p.render(scale=scale*2);im=bmp.to_pil().convert('RGB')
                        self.assertEqual(im.getpixel((5,5)),(255,0,0) if image else (255,255,255))
                        im.close();bmp.close();p.close()
    def test_non_uniform_scale_changes_the_whole_image(self):
        _,out=self.generate(True);p=PdfReader(out).pages[0];matrices=[list(v) for v,op in ContentStream(p.get_contents(),p.pdf).operations if op==b'cm']
        self.assertTrue(any(abs(float(m[0])-1.1)<.00001 and abs(float(m[3])-1.175)<.00001 for m in matrices),matrices)
    def test_finishing_margins_keep_their_physical_size(self):
        result,out=self.generate(True,HemSewPasses=[dict(TypeCode='SINGLE',LineThicknessMm=.06)])
        self.assertAlmostEqual(result['OutputWidthMm'],140);self.assertAlmostEqual(result['OutputHeightMm'],124)
        with pdfium.PdfDocument(out) as doc:
            p=doc[0];bmp=p.render(scale=2);im=bmp.to_pil().convert('RGB')
            px=lambda mm:round(mm*worker.MM*2)
            self.assertEqual(im.getpixel((px(5),px(20))),(255,255,255))
            self.assertEqual(im.getpixel((px(17),px(20))),(255,0,0))
            im.close();bmp.close();p.close()
    def test_signed_edges_and_fixed_page(self):
        for sign in (1, -1):
            for mode in ('PAGE', 'IMAGE', 'BOTH'):
                for scale in (1, 10):
                    with self.subTest(mode=mode, sign=sign, scale=scale):
                        delta = sign if mode != 'PAGE' else 0
                        edge = sign if mode == 'PAGE' else -sign if mode == 'IMAGE' else 0
                        result, out = self.generate(mode != 'PAGE', scale,
                            TargetWidthMm=100+10*delta, TargetHeightMm=80+14*delta,
                            EdgeLeftMm=3*edge, EdgeRightMm=7*edge, EdgeTopMm=5*edge, EdgeBottomMm=9*edge)
                        self.assertAlmostEqual(result['OutputWidthMm']*scale, 100 if mode == 'IMAGE' else 100+10*sign)
                        self.assertAlmostEqual(result['OutputHeightMm']*scale, 80 if mode == 'IMAGE' else 80+14*sign)
                        page = PdfReader(out).pages[0]
                        self.assertGreaterEqual(page.trimbox.left, 0)
                        self.assertLessEqual(page.trimbox.right, page.mediabox.right)
                        with pdfium.PdfDocument(out) as doc:
                            p = doc[0]
                            bmp = p.render(scale=scale*2)
                            im = bmp.to_pil().convert('RGB')
                            self.assertEqual(im.getpixel((5,5)), (255,255,255) if edge > 0 else (255,0,0))
                            # The blue rectangle starts at 40%, 37.5% of the source.
                            blue = im.getchannel('B').point(lambda b: 255 if b > 200 else 0)
                            from PIL import ImageChops
                            box = ImageChops.subtract(blue, im.getchannel('R')).getbbox()
                            self.assertAlmostEqual(box[0]/(2*worker.MM), 3*edge+.4*(100+10*delta), delta=.4)
                            self.assertAlmostEqual(box[1]/(2*worker.MM), 5*edge+.375*(80+14*delta), delta=.4)
                            im.close()
                            bmp.close()
                            p.close()

    def test_empty_page_rejected(self):
        with self.assertRaises(ValueError):
            self.generate(False, EdgeLeftMm=-107)

    def test_invalid_stretch_flag_rejected(self):
        with self.assertRaises(ValueError):self.generate(True,StretchImageToTarget='true')
if __name__=='__main__':unittest.main(verbosity=2)
