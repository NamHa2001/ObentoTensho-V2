using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Common;

namespace ObentoTensho.Api.Http;

// RFC 9457 ProblemDetails kèm errorCode và traceId (docs/srs/09 §2)
public static class ApiProblems
{
    private const string ContentType = "application/problem+json";

    private static readonly Dictionary<string, (int Status, string Title)> Known = new(StringComparer.Ordinal)
    {
        [ErrorCodes.ValidationFailed] = (StatusCodes.Status400BadRequest, "Dữ liệu không hợp lệ"),
        [ErrorCodes.Unauthenticated] = (StatusCodes.Status401Unauthorized, "Chưa xác thực"),
        [ErrorCodes.TokenExpired] = (StatusCodes.Status401Unauthorized, "Phiên đã hết hạn"),
        [ErrorCodes.InvalidCredentials] = (StatusCodes.Status401Unauthorized, "Email hoặc mật khẩu không đúng"),
        [ErrorCodes.Forbidden] = (StatusCodes.Status403Forbidden, "Không đủ quyền"),
        [ErrorCodes.NotFound] = (StatusCodes.Status404NotFound, "Không tìm thấy"),
        [ErrorCodes.AccountLocked] = (StatusCodes.Status423Locked, "Tài khoản đang bị khóa"),
        [ErrorCodes.TokenInvalid] = (StatusCodes.Status400BadRequest, "Liên kết không hợp lệ hoặc đã hết hạn"),
        [ErrorCodes.PreconditionFailed] = (StatusCodes.Status412PreconditionFailed, "Dữ liệu đã bị người khác thay đổi, hãy tải lại"),
        [ErrorCodes.PreconditionRequired] = (StatusCodes.Status428PreconditionRequired, "Thiếu If-Match (phiên bản dữ liệu)"),
        [ErrorCodes.DuplicateName] = (StatusCodes.Status409Conflict, "Tên đã tồn tại"),
        [ErrorCodes.AreaHasTables] = (StatusCodes.Status409Conflict, "Khu vực còn bàn"),
        [ErrorCodes.AreaInactive] = (StatusCodes.Status400BadRequest, "Khu vực không tồn tại hoặc đang tắt"),
        [ErrorCodes.SlotOverlap] = (StatusCodes.Status409Conflict, "Ca phục vụ bị chồng lấn"),
        [ErrorCodes.SlotOutsideOpeningHours] = (StatusCodes.Status409Conflict, "Ca phục vụ nằm ngoài giờ mở cửa"),
        [ErrorCodes.TableHasReservations] = (StatusCodes.Status409Conflict, "Bàn còn đặt bàn sắp tới"),
        [ErrorCodes.SlotHasReservations] = (StatusCodes.Status409Conflict, "Ca còn đặt bàn sắp tới"),
        [ErrorCodes.SlotFull] = (StatusCodes.Status409Conflict, "Ca đã đầy"),
        [ErrorCodes.DateOutOfRange] = (StatusCodes.Status400BadRequest, "Ngày giờ không nằm trong khoảng nhận đặt"),
        [ErrorCodes.OutsideOpeningHours] = (StatusCodes.Status400BadRequest, "Ngoài giờ mở cửa"),
        [ErrorCodes.OutsideServiceSlot] = (StatusCodes.Status400BadRequest, "Giờ đặt không thuộc ca phục vụ nào"),
        [ErrorCodes.DateBlocked] = (StatusCodes.Status400BadRequest, "Quán tạm ngừng nhận đặt vào thời gian này"),
        [ErrorCodes.ReservationLimit] = (StatusCodes.Status409Conflict, "Số điện thoại đã có đủ đặt bàn đang chờ"),
        [ErrorCodes.OtpRequired] = (StatusCodes.Status409Conflict, "Cần xác minh liên hệ"),
        [ErrorCodes.OtpInvalid] = (StatusCodes.Status422UnprocessableEntity, "Mã xác minh không đúng hoặc đã hết hạn"),
        [ErrorCodes.CaptchaFailed] = (StatusCodes.Status400BadRequest, "Xác minh chống máy tự động không thành công"),
        [ErrorCodes.InvalidTransition] = (StatusCodes.Status409Conflict, "Không thể chuyển sang trạng thái này"),
        [ErrorCodes.ContactNotConfirmed] = (StatusCodes.Status409Conflict, "Chưa gọi xác minh với khách"),
        [ErrorCodes.CallAttemptsExceeded] = (StatusCodes.Status409Conflict, "Đã gọi đủ số lần cho phép"),
        [ErrorCodes.TableConflict] = (StatusCodes.Status409Conflict, "Bàn đã có đặt bàn khác cùng ca"),
        [ErrorCodes.TableUnsuitable] = (StatusCodes.Status400BadRequest, "Bàn không phù hợp số khách hoặc đang tắt"),
        [ErrorCodes.CategoryHasItems] = (StatusCodes.Status409Conflict, "Danh mục còn món hoặc bài viết (kể cả mục đã xóa) nên không xóa được"),
        [ErrorCodes.CategoryInactive] = (StatusCodes.Status400BadRequest, "Danh mục không tồn tại hoặc đang ẩn"),
        [ErrorCodes.OptionGroupInUse] = (StatusCodes.Status409Conflict, "Nhóm tùy chọn đang được món sử dụng"),
        [ErrorCodes.OptionInvalid] = (StatusCodes.Status400BadRequest, "Lựa chọn tùy chọn không hợp lệ"),
        [ErrorCodes.OptionUnavailable] = (StatusCodes.Status400BadRequest, "Tùy chọn đã hết"),
        [ErrorCodes.ItemUnavailable] = (StatusCodes.Status400BadRequest, "Có món không đặt được"),
        [ErrorCodes.OrderLimit] = (StatusCodes.Status409Conflict, "Số điện thoại đã có đủ đơn đang xử lý"),
        [ErrorCodes.PaymentRequired] = (StatusCodes.Status409Conflict, "Đơn chưa thanh toán"),
        [ErrorCodes.MemberNotFound] = (StatusCodes.Status404NotFound, "Không tìm thấy thành viên với số điện thoại này"),
        [ErrorCodes.BillNotEmpty] = (StatusCodes.Status409Conflict, "Bàn còn món chưa hủy"),
        [ErrorCodes.InvoiceExists] = (StatusCodes.Status409Conflict, "Đơn này đã có yêu cầu xuất hóa đơn"),
        [ErrorCodes.DeliveryDisabled] = (StatusCodes.Status409Conflict, "Quán chưa nhận giao tận nơi"),
        [ErrorCodes.DeliveryTooFar] = (StatusCodes.Status422UnprocessableEntity, "Địa chỉ ngoài phạm vi giao hàng"),
        [ErrorCodes.AddressNotFound] = (StatusCodes.Status422UnprocessableEntity, "Không tìm thấy địa chỉ, vui lòng ghi rõ hơn"),
        [ErrorCodes.VoucherShippingOnly] = (StatusCodes.Status422UnprocessableEntity, "Mã này chỉ giảm phí ship cho đơn giao tận nơi"),
        [ErrorCodes.DeliveryUnavailable] = (StatusCodes.Status503ServiceUnavailable, "Chưa tính được phí giao hàng, vui lòng thử lại sau"),
        [ErrorCodes.PointsInsufficient] = (StatusCodes.Status409Conflict, "Không đủ điểm"),
        [ErrorCodes.FourEyesRequired] = (StatusCodes.Status409Conflict, "Cần người khác duyệt"),
        [ErrorCodes.VoucherInvalid] = (StatusCodes.Status400BadRequest, "Mã không hợp lệ"),
        [ErrorCodes.VoucherMinOrder] = (StatusCodes.Status400BadRequest, "Chưa đạt giá trị đơn tối thiểu"),
        [ErrorCodes.VoucherTierMismatch] = (StatusCodes.Status400BadRequest, "Mã không áp dụng cho hạng thành viên này"),
        [ErrorCodes.VoucherExhausted] = (StatusCodes.Status409Conflict, "Mã đã hết lượt dùng"),
        [ErrorCodes.DateOfBirthLocked] = (StatusCodes.Status409Conflict, "Không thể đổi ngày sinh lúc này, vui lòng liên hệ quán"),
        [ErrorCodes.EmailNotVerified] = (StatusCodes.Status409Conflict, "Cần xác thực email trước"),
        [ErrorCodes.PhoneNotVerified] = (StatusCodes.Status409Conflict, "Cần xác minh số điện thoại trước"),
        [ErrorCodes.PhoneTaken] = (StatusCodes.Status409Conflict, "Số điện thoại đã được tài khoản khác xác minh"),
        [ErrorCodes.GameDisabled] = (StatusCodes.Status409Conflict, "Quán đang tạm tắt mini game"),
        [ErrorCodes.NicknameTaken] = (StatusCodes.Status409Conflict, "Biệt danh đã có người dùng"),
        [ErrorCodes.NicknameLocked] = (StatusCodes.Status409Conflict, "Biệt danh chỉ đổi được 30 ngày một lần"),
        [ErrorCodes.GameNoTickets] = (StatusCodes.Status409Conflict, "Bạn đã hết vé chơi"),
        [ErrorCodes.GameSessionOpen] = (StatusCodes.Status409Conflict, "Bạn đang có một lượt chơi chưa kết thúc"),
        [ErrorCodes.GameDailyLimit] = (StatusCodes.Status429TooManyRequests, "Hôm nay bạn đã chơi đủ số lượt, mai quay lại nhé"),
        [ErrorCodes.GameCooldown] = (StatusCodes.Status429TooManyRequests, "Chờ vài giây rồi chơi lượt mới"),
        [ErrorCodes.GameSessionClosed] = (StatusCodes.Status409Conflict, "Lượt chơi này đã nộp điểm"),
        [ErrorCodes.GameSessionExpired] = (StatusCodes.Status409Conflict, "Lượt chơi đã quá hạn nộp điểm"),
        [ErrorCodes.StepUpRequired] = (StatusCodes.Status401Unauthorized, "Cần xác thực lại trước thao tác này"),
        [ErrorCodes.EmailTaken] = (StatusCodes.Status409Conflict, "Email đã được dùng"),
        [ErrorCodes.LastSuperAdmin] = (StatusCodes.Status409Conflict, "Không thể khóa hoặc hạ quyền SuperAdmin cuối cùng"),
        [ErrorCodes.LocaleNotReady] = (StatusCodes.Status409Conflict, "Ngôn ngữ chưa đủ bản dịch đã duyệt để bật"),
        [ErrorCodes.CannotChangeSelf] = (StatusCodes.Status409Conflict, "Không thể tự khóa tài khoản của mình"),
        [ErrorCodes.InviteAlreadyAccepted] = (StatusCodes.Status409Conflict, "Nhân viên đã nhận lời mời"),
        [ErrorCodes.ReviewNotAllowed] = (StatusCodes.Status400BadRequest, "Đơn hoặc món này không đánh giá được"),
        [ErrorCodes.ReviewExists] = (StatusCodes.Status409Conflict, "Bạn đã đánh giá mục này"),
        [ErrorCodes.ReviewLocked] = (StatusCodes.Status409Conflict, "Đánh giá đã quá thời gian sửa"),
        [ErrorCodes.VoucherLoginRequired] = (StatusCodes.Status400BadRequest, "Cần đăng nhập để dùng mã này"),
        [ErrorCodes.VoucherInUse] = (StatusCodes.Status409Conflict, "Voucher đã được dùng, chỉ có thể tắt"),
        [ErrorCodes.FileInvalid] = (StatusCodes.Status400BadRequest, "Tệp không đúng định dạng hoặc mẫu"),
        [ErrorCodes.FileTooLarge] = (StatusCodes.Status413PayloadTooLarge, "Tệp quá lớn hoặc quá nhiều dòng"),
        [ErrorCodes.RateLimited] = (StatusCodes.Status429TooManyRequests, "Quá nhiều yêu cầu, vui lòng thử lại sau"),
        [ErrorCodes.InternalError] = (StatusCodes.Status500InternalServerError, "Lỗi hệ thống"),
    };

    public static ProblemDetails Create(HttpContext http, string errorCode, IReadOnlyDictionary<string, string[]>? fieldErrors = null)
    {
        var (status, title) = Known.TryGetValue(errorCode, out var known) ? known : (StatusCodes.Status400BadRequest, errorCode);

        ProblemDetails problem = fieldErrors is { Count: > 0 }
            ? new ValidationProblemDetails(fieldErrors.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal))
            : new ProblemDetails();

        problem.Status = status;
        problem.Title = title;
        problem.Type = "/errors/" + errorCode.ToLowerInvariant().Replace('_', '-');
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? http.TraceIdentifier;
        return problem;
    }

    public static ObjectResult ToActionResult(this ProblemDetails problem) =>
        new(problem) { StatusCode = problem.Status, ContentTypes = { ContentType } };

    public static ObjectResult ToProblem(this ControllerBase controller, Result result)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(result);
        var errorCode = result.ErrorCode ?? ErrorCodes.InternalError;
        return Create(controller.HttpContext, errorCode, result.FieldErrors).ToActionResult();
    }

    public static Task WriteAsync(HttpContext http, string errorCode)
    {
        var problem = Create(http, errorCode);
        http.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return http.Response.WriteAsJsonAsync(problem, options: null, contentType: ContentType, http.RequestAborted);
    }
}
