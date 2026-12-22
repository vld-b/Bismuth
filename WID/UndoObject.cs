using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Input.Inking;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace WID
{
    public delegate void NewRefsTrigger(List<NewStrokereference> newRefs);

    public interface ICanUpdateStrokeReferences
    {
        public void UpdateStrokeReferences(List<NewStrokereference> newStrokeReferences);
    }

    public abstract class UndoObject
    {

        public abstract void Undo();
        public abstract void Redo();
        protected void UpdateStrokeReferencesCommon(List<InkStroke> strokes, List<NewStrokereference> newStrokeReferences)
        {
            for (int i = 0; i < strokes.Count; ++i)
                for (int j = 0; j < newStrokeReferences.Count; ++j)
                    if (newStrokeReferences[j].oldStroke == strokes[i])
                        strokes[i] = newStrokeReferences[j].newStroke;
        }

        protected List<InkStroke> CloneStrokesAndUpdateReferences(List<InkStroke> strokes, EventHandler<InkStroke>? strokeAction)
        {
            List<InkStroke> clonedStrokes = new List<InkStroke>();
            List<NewStrokereference> newRefs = new List<NewStrokereference>();
            foreach (InkStroke s in strokes)
            {
                InkStroke clone = s.Clone();
                clonedStrokes.Add(clone);
                newRefs.Add(new NewStrokereference(s, clone));
                strokeAction?.Invoke(this, s);
            }
            containingSystem.UpdateStrokeReferences(newRefs);

            return clonedStrokes;
        }

        protected UndoRedoSystem containingSystem;

        public UndoObject(UndoRedoSystem containingSystem)
        {
            this.containingSystem = containingSystem;
        }
    }

    public class NewStrokereference
    {
        public InkStroke oldStroke;
        public InkStroke newStroke;

        public NewStrokereference(InkStroke oldStroke, InkStroke newStroke)
        {
            this.oldStroke = oldStroke;
            this.newStroke = newStroke;
        }
    }

    public class MovedStroke
    {
        public InkStroke stroke;
        public Matrix3x2 oldTransform;
        public Matrix3x2 newTransform;

        public MovedStroke(InkStroke stroke, Matrix3x2 oldTransform, Matrix3x2 newTransform)
        {
            this.stroke = stroke;
            this.oldTransform = oldTransform;
            this.newTransform = newTransform;
        }
    }

    public class RecoloredStroke
    {
        public InkStroke stroke;
        public Color oldColor;

        public RecoloredStroke(InkStroke stroke, Color oldColor)
        {
            this.stroke = stroke;
            this.oldColor = oldColor;
        }
    }

    public sealed class UndoAddStroke : UndoObject, ICanUpdateStrokeReferences
    {
        public List<InkStroke> strokes { get; private set; }
        public InkPresenter inkPres { get; private set; }

        public override void Undo()
        {
            foreach (InkStroke s in inkPres.StrokeContainer.GetStrokes())
                s.Selected = false;

            strokes = CloneStrokesAndUpdateReferences(strokes, (sender, s) => s.Selected = true);

            inkPres.StrokeContainer.DeleteSelected();
        }

        public override void Redo()
        {
            inkPres.StrokeContainer.AddStrokes(strokes);
        }

        public void UpdateStrokeReferences(List<NewStrokereference> newStrokeReferences)
        {
            UpdateStrokeReferencesCommon(strokes, newStrokeReferences);
        }

        public UndoAddStroke(List<InkStroke> strokes, InkPresenter inkPres, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.strokes = strokes;
            this.inkPres = inkPres;
        }
    }

    public sealed class UndoDeleteStroke : UndoObject, ICanUpdateStrokeReferences
    {
        public List<InkStroke> strokes { get; private set; }
        public InkPresenter inkPres { get; private set; }

        public override void Undo()
        {
            inkPres.StrokeContainer.AddStrokes(strokes);
        }

        public override void Redo()
        {
            foreach (InkStroke s in inkPres.StrokeContainer.GetStrokes())
                s.Selected = false;

            strokes = CloneStrokesAndUpdateReferences(strokes, (sender, s) => s.Selected = true);

            inkPres.StrokeContainer.DeleteSelected();
        }

        public void UpdateStrokeReferences(List<NewStrokereference> newStrokeReferences)
        {
            UpdateStrokeReferencesCommon(strokes, newStrokeReferences);
        }

        public UndoDeleteStroke(List<InkStroke> strokes, InkPresenter inkPres, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.strokes = CloneStrokesAndUpdateReferences(strokes, null);
            this.inkPres = inkPres;
        }
    }

    //public sealed class UndoAddPages : UndoObject
    //{
    //    public IList<NotebookPage> pages { get; private set; }
    //    public Panel parent { get; private set; }

    //    List<StorageFile> affectedMoves = new List<StorageFile>();
    //    List<RenameItem> affectedRenames = new List<RenameItem>();
    //    private int pageIndex = -1;

    //    public override void Undo()
    //    {
    //        pageIndex = parent.Children.IndexOf(pages[0]);
    //        affectedMoves.Clear();
    //        affectedRenames.Clear();
    //        foreach (NotebookPage page in pages)
    //        {
    //            parent.Children.Remove(page);
    //            containingSystem.pendingCreations.Remove(page.inkFileName);
    //            containingSystem.pendingDeletions.Add(page.inkFileName);
    //            if (page.hasBg)
    //            {
    //                containingSystem.pendingDeletions.Add(page.bgFileName);
    //                containingSystem.pendingMoves.RemoveAll((f) =>
    //                {
    //                    bool shouldDelete = f.Name == page.bgFileName;
    //                    if (shouldDelete)
    //                        affectedMoves.Add(f);
    //                    return shouldDelete;
    //                });
    //                containingSystem.pendingRenames.RemoveAll((rn) =>
    //                {
    //                    bool shouldDelete = rn.to == page.bgFileName;
    //                    if (shouldDelete)
    //                        affectedRenames.Add(rn);
    //                    return shouldDelete;
    //                });
    //            }
    //        }
    //    }

    //    public override void Redo()
    //    {
    //        for (int i = 0; i < pages.Count; ++i)
    //        {
    //            parent.Children.Insert(pageIndex+i, pages[i]);
    //            containingSystem.pendingCreations.Add(pages[i].inkFileName);
    //            containingSystem.pendingDeletions.Remove(pages[i].inkFileName);
    //            if (pages[i].hasBg)
    //            {
    //                containingSystem.pendingDeletions.Remove(pages[i].bgFileName);
    //            }
    //        }
    //        containingSystem.pendingMoves.Add(affectedMoves);
    //        containingSystem.pendingRenames.Add(affectedRenames);
    //    }

    //    public UndoAddPages(IList<NotebookPage> pages, Panel parent, UndoRedoSystem containingSystem) : base(containingSystem)
    //    {
    //        this.pages = pages;
    //        this.parent = parent;
    //    }
    //}

    public sealed class UndoMoveStrokes : UndoObject, ICanUpdateStrokeReferences
    {
        public List<MovedStroke> movedStrokes { get; private set; }

        public override void Undo()
        {
            foreach (MovedStroke stroke in movedStrokes)
                stroke.stroke.PointTransform = stroke.oldTransform;
        }

        public override void Redo()
        {
            foreach (MovedStroke stroke in movedStrokes)
                stroke.stroke.PointTransform = stroke.newTransform;
        }

        public void UpdateStrokeReferences(List<NewStrokereference> newStrokeReferences)
        {
            for (int i = 0; i < movedStrokes.Count; ++i)
                for (int j = 0; j < newStrokeReferences.Count; ++j)
                    if (newStrokeReferences[j].oldStroke == movedStrokes[i].stroke)
                        movedStrokes[i].stroke = newStrokeReferences[j].newStroke;
        }

        public UndoMoveStrokes(List<MovedStroke> movedStrokes, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.movedStrokes = movedStrokes;
        }
    }

    public sealed class UndoRecolorStrokes : UndoObject, ICanUpdateStrokeReferences
    {
        List<RecoloredStroke> recoloredStrokes;
        Color newColor;

        public override void Undo()
        {
            foreach (RecoloredStroke s in recoloredStrokes)
            {
                InkDrawingAttributes attrs = s.stroke.DrawingAttributes;
                attrs.Color = s.oldColor;
                s.stroke.DrawingAttributes = attrs;
            }
        }

        public override void Redo()
        {
            foreach (RecoloredStroke s in recoloredStrokes)
            {
                InkDrawingAttributes attrs = s.stroke.DrawingAttributes;
                attrs.Color = newColor;
                s.stroke.DrawingAttributes = attrs;
            }
        }

        public void UpdateStrokeReferences(List<NewStrokereference> newStrokeReferences)
        {
            for (int i = 0; i < recoloredStrokes.Count; ++i)
                for (int j = 0; j < newStrokeReferences.Count; ++j)
                    if (newStrokeReferences[j].oldStroke == recoloredStrokes[i].stroke)
                        recoloredStrokes[i].stroke = newStrokeReferences[j].newStroke;
        }

        public UndoRecolorStrokes(List<RecoloredStroke> recoloredStrokes, Color newColor, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.recoloredStrokes = recoloredStrokes;
            this.newColor = newColor;
        }
    }

    public class UndoAddOnPageElement : UndoObject
    {
        private NotebookPage parentPage;
        private IOnPageItem el;

        public override void Undo()
        {
            parentPage.RemoveOnPageItemFromPage(el);
            containingSystem.pending.RemovePendingCreations(el.FileName);
            containingSystem.pending.AddPendingDeletions(el.FileName);
            if (el is OnPageText txt)
                containingSystem.notebookConfig!.DeleteTextWithId(txt.id);
            else if (el is OnPageImage img)
                containingSystem.notebookConfig!.DeleteImageWithId(img.id);
        }

        public override void Redo()
        {
            parentPage.AddOnPageItemToPage(el);
            containingSystem.pending.AddPendingCreations(el.FileName);
            containingSystem.pending.RemovePendingDeletions(el.FileName);
            // On redoing, the id's don't have to be reassigned because IOnPageItem would receive the same id. config file has to be notified anyway
            foreach(PageConfig pageConfig in containingSystem.notebookConfig!.pageMapping)
            {
                if (pageConfig.id != parentPage.id)
                    continue;

                if (el is OnPageText txt)
                {
                    pageConfig.textBoxes.Add(
                        new TextData(containingSystem.notebookConfig.GetNewTextID(), parentPage.id, txt.Width, txt.Height, txt.Top, txt.Left)
                        );
                }
                else if (el is OnPageImage img)
                {
                    pageConfig.images.Add(
                        new ImageData(containingSystem.notebookConfig.GetNewImageID(), parentPage.id, img.Width, img.Height, img.Top, img.Left)
                        );
                }
            }
        }

        public UndoAddOnPageElement(NotebookPage parentPage, IOnPageItem el, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.parentPage = parentPage;
            this.el = el;
        }
    }

    public sealed class UndoRemoveOnPageElement : UndoAddOnPageElement
    {
        public override void Undo()
        {
            base.Redo();
        }

        public override void Redo()
        {
            base.Undo();
        }

        public UndoRemoveOnPageElement(NotebookPage parentPage, IOnPageItem el, UndoRedoSystem containingSystem) : base(parentPage, el, containingSystem) { }
    }

    public sealed class UndoMoveOnPageElement : UndoObject
    {
        IOnPageItem item;
        double oldX, oldY, newX, newY;
        private TextData? txt;
        private ImageData? img;

        public override void Undo()
        {
            item.SetPos(oldX, oldY);
            if (txt is not null)
            {
                txt.top = oldY;
                txt.left = oldX;
            }
            else if (img is not null)
            {
                img.top = oldY;
                img.left = oldX;
            }
        }

        public override void Redo()
        {
            item.SetPos(newX, newY);
            if (txt is not null)
            {
                txt.top = newY;
                txt.left = newX;
            }
            else if (img is not null)
            {
                img.top = newY;
                img.left = newX;
            }
        }

        public UndoMoveOnPageElement(IOnPageItem item, double oldX, double oldY, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.item = item;
            this.oldX = oldX;
            this.oldY = oldY;
            newX = item.Left;
            newY = item.Top;
            foreach (PageConfig pageConfig in containingSystem.notebookConfig!.pageMapping)
            {
                if (pageConfig.id != item.GetContainingPageId())
                    continue;

                if (item is OnPageText)
                {
                    foreach (TextData txtData in pageConfig.textBoxes)
                    {
                        if (txtData.id == item.GetId())
                        {
                            this.txt = txtData;
                            return;
                        }
                    }
                }
                else if (item is OnPageImage)
                {
                    foreach (ImageData imgData in pageConfig.images)
                    {
                        if (imgData.id == item.GetId())
                        {
                            this.img = imgData;
                            return;
                        }
                    }
                }
            }
        }
    }

    public sealed class UndoResizeOnPageElement : UndoObject
    {
        IOnPageItem item;
        double oldWidth, oldHeight, newWidth, newHeight;
        private TextData? txt;
        private ImageData? img;

        public override void Undo()
        {
            item.SetDimensions(oldWidth, oldHeight);
            if (txt is not null)
            {
                txt.width = oldWidth;
                txt.height = oldHeight;
            }
            else if (img is not null)
            {
                img.width = oldWidth;
                img.height = oldHeight;
            }
        }

        public override void Redo()
        {
            item.SetDimensions(newWidth, newHeight);
            if (txt is not null)
            {
                txt.width = newWidth;
                txt.height = newHeight;
            }
            else if (img is not null)
            {
                img.width = newWidth;
                img.height = newHeight;
            }
        }

        public UndoResizeOnPageElement(IOnPageItem item, double oldWidth, double oldHeight, UndoRedoSystem containingSystem) : base(containingSystem)
        {
            this.item = item;
            this.oldWidth = oldWidth;
            this.oldHeight = oldHeight;
            newWidth = item.Width;
            newHeight = item.Height;
            foreach (PageConfig pageConfig in containingSystem.notebookConfig!.pageMapping)
            {
                if (pageConfig.id != item.GetContainingPageId())
                    continue;

                if (item is OnPageText)
                {
                    foreach (TextData txtData in pageConfig.textBoxes)
                    {
                        if (txtData.id == item.GetId())
                        {
                            this.txt = txtData;
                            return;
                        }
                    }
                }
                else if (item is OnPageImage)
                {
                    foreach (ImageData imgData in pageConfig.images)
                    {
                        if (imgData.id == item.GetId())
                        {
                            this.img = imgData;
                            return;
                        }
                    }
                }
            }
        }
    }
}