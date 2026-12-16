namespace Capstone.Core.Model;

/// <summary>Anyone the shop can contact. The email and SMS services need nothing more than this.</summary>
public interface IUser
{
    string Name { get; }

    /// <summary>"" when the shop doesn't have a number.</summary>
    string Phone { get; }
}
