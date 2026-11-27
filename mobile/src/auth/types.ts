export type UserRole = 'Admin' | 'Operator';

export type User = {
  id: string;
  email: string;
  displayName: string;
  role: UserRole;
};

/** Shape of POST /api/auth/login, also what is kept in secure storage. */
export type Session = {
  accessToken: string;
  expiresAt: string;
  user: User;
};
