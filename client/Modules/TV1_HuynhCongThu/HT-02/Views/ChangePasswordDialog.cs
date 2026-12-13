using System.Net.Sockets;
using System.Text.Json;
using ThuVienDAU.Models;
using ThuVienDAU.Presentation;
using ThuVienDAU.Services;

namespace ThuVienDAU.Forms;

public sealed class ChangePasswordDialog : StyledForm
{
    private readonly AuthenticationService authenticationService;
    private readonly SessionInfo session;
    private readonly TextBox currentBox = new() { Name = "currentPasswordBox", UseSystemPasswordChar = true, MaxLength = 256 };
    private readonly TextBox nextBox = new() { Name = "newPasswordBox", UseSystemPasswordChar = true, MaxLength = 256 };
    private readonly TextBox confirmBox = new() { Name = "confirmPasswordBox", UseSystemPasswordChar = true, MaxLength = 256 };
    private readonly Label statusLabel = Ui.Label("", 13, false, 36);
    private readonly Button cancelButton;
    private readonly Button saveButton;

    public ChangePasswordDialog(AuthenticationService authenticationService, SessionInfo session)
    {
        this.authenticationService = authenticationService;
        this.session = session;

        Text = "Cài đặt · Đổi mật khẩu";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = UiTheme.Size(540, 470);
        Padding = UiTheme.Insets(20);

        statusLabel.ForeColor = UiTheme.Primary;
        statusLabel.Visible = false;

        cancelButton = Ui.Button("Hủy", () => { DialogResult = DialogResult.Cancel; Close(); });
        cancelButton.Name = "changePasswordCancelButton";
        cancelButton.DialogResult = DialogResult.Cancel;

        saveButton = Ui.AsyncButton("Lưu mật khẩu", SaveAsync, true);
        saveButton.Name = "changePasswordSaveButton";

        var accountInfo = Ui.Label($"{session.DisplayName} ({session.Username} · {UiText.Display(session.Role)})", 14, true, 26);
        accountInfo.ForeColor = UiTheme.Muted;

        var content = Ui.Card("Đổi mật khẩu tài khoản", Ui.Stack(
            accountInfo,
            Ui.Field("Mật khẩu hiện tại *", currentBox),
            Ui.Field("Mật khẩu mới * (8–256 ký tự)", nextBox),
            Ui.Field("Nhập lại mật khẩu mới *", confirmBox),
            statusLabel));

        Ui.Page(this, "", content, Ui.Footer("", cancelButton, saveButton));
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    private async Task SaveAsync()
    {
        statusLabel.Visible = false;
        statusLabel.Text = "";

        if (string.IsNullOrEmpty(currentBox.Text))
        {
            ShowValidationError("Nhập mật khẩu hiện tại.", currentBox);
            return;
        }
        if (string.IsNullOrWhiteSpace(nextBox.Text) || nextBox.Text.Length is < 8 or > 256)
        {
            ShowValidationError("Mật khẩu mới phải từ 8–256 ký tự.", nextBox);
            return;
        }
        if (nextBox.Text == currentBox.Text)
        {
            ShowValidationError("Mật khẩu mới phải khác mật khẩu hiện tại.", nextBox);
            return;
        }
        if (confirmBox.Text != nextBox.Text)
        {
            ShowValidationError("Xác nhận mật khẩu mới chưa khớp.", confirmBox);
            return;
        }

        cancelButton.Enabled = false;
        saveButton.Enabled = false;
        UseWaitCursor = true;
        try
        {
            await authenticationService.ChangePasswordAsync(session.SessionId, currentBox.Text, nextBox.Text);
            if (IsDisposed) return;
            UiDialog.Show(this, "Đã đổi mật khẩu thành công.", "Đổi mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or ArgumentException or IOException or SocketException or JsonException or OperationCanceledException)
        {
            if (!IsDisposed)
                ShowValidationError(ex is OperationCanceledException ? "Hết thời gian chờ server." : ex.Message, currentBox);
        }
        finally
        {
            if (!IsDisposed)
            {
                cancelButton.Enabled = true;
                saveButton.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }

    private void ShowValidationError(string message, Control focusTarget)
    {
        statusLabel.Text = message;
        statusLabel.Visible = true;
        statusLabel.Parent?.PerformLayout();
        focusTarget.Focus();
    }
}
