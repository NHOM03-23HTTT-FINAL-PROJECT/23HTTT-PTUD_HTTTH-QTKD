import { ApiError, postAnonymous } from '@/lib/http/client';
import { RecoveryError, type OtpDispatch, type ResetPasswordRequest, type ResetResult, type VerifyResult } from '../types/passwordRecovery';

async function recoveryRequest<T>(action: 'send' | 'verify' | 'reset', body: unknown): Promise<T> {
  try {
    return await postAnonymous<T>(`/auth/password/recovery/${action}`, body);
  } catch (error) {
    if (error instanceof ApiError) {
      switch (error.code) {
        case 'EMAIL_FAILED':
        case 'INVALID_CODE':
        case 'RATE_LIMITED':
        case 'TOKEN_EXPIRED':
        case 'WEAK_PASSWORD':
        case 'SAME_AS_CURRENT':
          throw new RecoveryError(error.code);
      }
    }
    throw new RecoveryError(action === 'send' ? 'EMAIL_FAILED' : 'SAVE_FAILED');
  }
}

export const passwordRecoveryApi = {
  async sendOtp(identifier: string): Promise<OtpDispatch> {
    return recoveryRequest('send', { identifier });
  },

  async verifyOtp(identifier: string, code: string): Promise<VerifyResult> {
    return recoveryRequest('verify', { identifier, code });
  },

  async resetPassword(request: ResetPasswordRequest): Promise<ResetResult> {
    return recoveryRequest('reset', request);
  },
};
