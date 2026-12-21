namespace Mpai.Mas.Server;

// The mailbox of MPAI as a Service (SmtpMailSender.cs of Apps\MAS\Server, compiled in here, so that the Avatar Conference Server sends the invitations as the Service sends its mail):
// this is the interface it implements.
internal interface IMailSender
{
    void Send(string to, string subject, string body);
    void Send(string to, string subject, string body, string? replyTo) => Send(to, subject, body);
}
