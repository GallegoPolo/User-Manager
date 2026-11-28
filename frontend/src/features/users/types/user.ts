export interface User {
  id: string;
  name: string;
  email: string;
  createdAt: string;
}

export interface RenameUserData {
  name: string;
}

export interface Me extends User {
  avatarVersion: string | null;
}
