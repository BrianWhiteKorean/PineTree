using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class TopBarCalendarRegression
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const int LeftButtonDown = 0x0201;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            var application = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            var topBarType = application.GetType("PineTree.UserControls.UcTopBar", true);
            using (var window = new Form { ClientSize = new Size(1050, 420), ShowInTaskbar = false })
            using (var topBar = (Control)Activator.CreateInstance(topBarType))
            {
                var outside = new Button { Location = new Point(30, 340), Text = "Outside" };
                window.Controls.Add(outside);
                window.Controls.Add(topBar);
                window.Show();
                Application.DoEvents();

                var dateProperty = topBarType.GetProperty("SelectedDate");
                var setDate = topBarType.GetMethod("SetSelectedDate");
                var openCalendar = topBarType.GetMethod("ShowCalendarDropDown", PrivateInstance);
                var popupField = topBarType.GetField("_calendarDropDown", PrivateInstance);
                var startingDate = new DateTime(2026, 11, 15);
                var selectedDate = new DateTime(2026, 12, 10);
                setDate.Invoke(topBar, new object[] { startingDate });

                int dateChanges = 0;
                EventHandler onDateChanged = delegate { dateChanges++; };
                topBarType.GetEvent("SelectedDateChanged").AddEventHandler(topBar, onDateChanged);
                openCalendar.Invoke(topBar, null);
                var popup = (ToolStripDropDown)popupField.GetValue(topBar);
                Check(popup.Visible, "Calendar opens");
                var calendar = (MonthCalendar)((ToolStripControlHost)popup.Items[0]).Control;
                Check(calendar.SelectionStart == startingDate, "Calendar reflects the selected date");

                var outsideClick = Message.Create(outside.Handle, LeftButtonDown, (IntPtr)1, (IntPtr)0x00090009);
                Application.FilterMessage(ref outsideClick);
                Check(!popup.Visible && !popup.IsDisposed, "Outside click closes the calendar while keeping it reusable");
                Check((DateTime)dateProperty.GetValue(topBar) == startingDate && dateChanges == 0,
                    "Dismissal keeps the selected date");

                openCalendar.Invoke(topBar, null);
                Check(popup.Visible && ReferenceEquals(popup, popupField.GetValue(topBar)), "Calendar reopens after dismissal");
                typeof(MonthCalendar).GetMethod("OnDateSelected", PrivateInstance)
                    .Invoke(calendar, new object[] { new DateRangeEventArgs(selectedDate, selectedDate) });
                Check(!popup.Visible && dateChanges == 1 && (DateTime)dateProperty.GetValue(topBar) == selectedDate,
                    "Selecting a date dismisses the popup and raises one date change");

                openCalendar.Invoke(topBar, null);
                Check(calendar.SelectionStart == selectedDate, "Reopened calendar highlights the updated date");
                topBar.Hide();
                Check(!popup.Visible, "Hiding the bar dismisses the popup");
                topBar.Show();
                openCalendar.Invoke(topBar, null);
                topBar.Dispose();
                Check(popup.IsDisposed && calendar.IsDisposed, "Disposing the bar releases the popup and hosted calendar");
            }

            Console.WriteLine("PASS: calendar dismissal, selection, reuse and disposal");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
