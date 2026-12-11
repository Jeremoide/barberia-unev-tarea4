[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
using FadeFlow.Personal;

namespace FadeFlow.Personal.Tests;

public class PublicReservationTests
{
    [Fact]
    public void PublicFormIsUnderApplicationBaseAndIncludesAntiForgeryAndHoneypot()
    {
        var choices = new PublicReservationChoices(
            [new ScheduleOption(4, "Isaac")], [new ScheduleOption(8, "Corte clásico")]);
        var input = new PublicReservationInput("Cliente", "8095551212", "", 4, 8,
            "", "89a833bb-b74c-442c-adb3-7a01a501cc22");

        var html = StaffPages.PublicReservationForm(choices, input, "csrf-test", "/personal");

        Assert.Contains("<base href=\"/personal/\">", html);
        Assert.Contains("action=\"reservar\"", html);
        Assert.Contains("name=\"__RequestVerificationToken\" value=\"csrf-test\"", html);
        Assert.Contains("name=\"sitio_web\"", html);
        Assert.Contains("value=\"4\" selected>Isaac", html);
        Assert.Contains("value=\"8\" selected>", html);
    }

    [Fact]
    public void PublicFormEscapesUntrustedValuesAndDistinguishesRegisteredRequest()
    {
        var choices = new PublicReservationChoices(
            [new ScheduleOption(4, "<script>barbero</script>")], []);
        var input = new PublicReservationInput("<img src=x onerror=alert(1)>", "8095551212", "",
            0, 0, "", "89a833bb-b74c-442c-adb3-7a01a501cc22");

        var html = StaffPages.PublicReservationForm(choices, input, "csrf-test", registered: true);

        Assert.DoesNotContain("<img src=x", html);
        Assert.DoesNotContain("<script>barbero", html);
        Assert.Contains("registrada como pendiente", html);
        Assert.Contains("type=\"datetime-local\"", html);
    }

    [Fact]
    public void StaffAgendaMarksPublicBookingForAssignedBarberAndReception()
    {
        var reception = new StaffIdentity(12, "Recepción", "recepcion", StaffRoles.Recepcionista, 0);
        var booking = new StaffAppointment(91, new DateTime(2030, 1, 2, 10, 0, 0),
            "Cliente", "Isaac", "Corte", "PENDIENTE", null, false, PublicBooking: true);

        var html = StaffPages.Agenda(reception, [booking], "csrf-test", "/personal");

        Assert.Contains("Solicitud web", html);
        Assert.Contains("citas/91/cancelar", html);
    }
}
