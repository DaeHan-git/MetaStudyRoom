
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ReturnToHome : MonoBehaviour
{
    // 중복 퇴장 방지
    private bool isLeaving = false;

    public async void GoHome()
    {
        if (isLeaving)
            return;

        isLeaving = true;

        try
        {
            string uid = FirebaseManager.CurrentUserId;
            string roomId = RoomSelectionContext.RoomId;

            Debug.Log("[ReturnToHome] 방 퇴장 시작");

            // 1. 타이머 중지 및 남은 공부 시간 저장
            if (StudyTimerService.Instance != null)
            {
                await StudyTimerService.Instance.EndRoomAsync();

                Debug.Log("[ReturnToHome] 공부 시간 저장 완료");
            }

            // 2. Firebase 방 참여 정보 제거
            if (!string.IsNullOrEmpty(uid) &&
                !string.IsNullOrEmpty(roomId))
            {
                await RoomFirestoreService.LeaveRoomAsync(
                    uid, roomId);

                Debug.Log("[ReturnToHome] 방 퇴장 완료");
            }

            // 3. 선택된 방 정보 초기화
            RoomSelectionContext.Clear();

            // 4. Home 씬 이동
            SceneManager.LoadScene("Home");
        }
        catch (Exception e)
        {
            Debug.LogError(
                "[ReturnToHome] 방 퇴장 실패: " + e.Message);

            // 실패 시 다시 퇴장 버튼을 누를 수 있도록 처리
            isLeaving = false;
        }
    }
}
